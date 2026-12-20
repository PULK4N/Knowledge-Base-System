using System.Text.Json;
using ActionModule.Shared.Models;
using IdentityModule.Application.SessionKeys;
using IdentityModule.Shared;
using Microsoft.AspNetCore.DataProtection;
using ProjectModule.Shared;
using EventSourcing.Shared.Models;
using ProjectModule.Persistence.Interfaces;
using SandboxModule.Application.Commands;
using SandboxModule.Application.Hooks;
using SandboxModule.Application.Queries;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;
using SharedModule.DistributedMessaging.Consuming;
using SharedModule.DistributedMessaging.Publishing;

namespace SandboxModule.Application.Tests;

public sealed class SandboxMessageAndQueueTests
{
    [Fact]
    public async Task AMessageToASandboxGoesToItsAgent()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var threadId = Guid.NewGuid();
        var owner = new UserId(world.OtherAgent.Id.Value);
        await SandboxRuntimeTests.Save(world, new SandboxProvisionedV1());
        await SandboxRuntimeTests.Save(world, new SandboxAgentsReadyV1([owner]));
        await SandboxRuntimeTests.Save(world, new SandboxThreadAssignedV1(threadId, owner));

        var publisher = new Publisher();
        await new SendSandboxMessageCommand(publisher, world.Projects)
        {
            ProjectId = world.ProjectId, SandboxId = world.SandboxId, ThreadId = threadId, Text = "Build it"
        }.Execute(SandboxTestWorld.Administrator);

        Assert.Empty(world.Store.EventsOf<SandboxMessageSentV1>());
        var (queue, sent) = Assert.Single(publisher.Sent);
        Assert.Equal(AgentQueue.ForSandbox(world.SandboxId), queue);
        Assert.Equal((owner.Value, threadId, "Build it"), (sent.AgentId!.Value, sent.ThreadId!.Value, sent.Text));
        Assert.NotNull(sent.MessageId);
    }

    [Fact]
    public async Task AMessageToAnUnknownSandboxIsRefused()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);

        var publisher = new Publisher();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new SendSandboxMessageCommand(publisher, world.Projects)
            {
                ProjectId = world.ProjectId, SandboxId = Guid.NewGuid(), Text = "Build it"
            }.Execute(SandboxTestWorld.Administrator));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARequestWithAutoCompactQueuesACompactForItsThread(bool autoCompact)
    {
        var world = await SandboxTestWorld.Create(interrupt: false, autoCompact: autoCompact);
        await world.Request("""{"target":"API"}""").Execute(world.Agent);

        var sent = await RunHook(world, world.Store.Written.Single(p => p.EventData is HostActionRequestedV1));

        if (!autoCompact)
        {
            Assert.Empty(sent);
            return;
        }

        var (queue, message) = Assert.Single(sent);
        Assert.Equal(AgentQueue.NameFor(world.Agent.Id.Value), queue);
        Assert.Equal(AgentQueueMessage.CompactKind, message.Kind);
        Assert.Equal(Guid.Parse("55555555-5555-5555-5555-555555555555"), message.ThreadId);
    }

    [Fact]
    public async Task ACompletedRequestQueuesTheRenderedResultForItsThread()
    {
        var world = await SandboxTestWorld.Create(interrupt: false, resultMessage: "{actionName} {status} {exitCode} {files} {outputDir}");
        var requestId = (await world.Request("""{"target":"API"}""").Execute(world.Agent)).RequestId!.Value;
        await new ClaimHostActionRequestCommand(world.Handler) { RequestId = requestId }.Execute(SandboxTestWorld.Administrator);
        await new CompleteHostActionRequestCommand(world.Handler)
        {
            RequestId = requestId, Outcome = HostActionOutcome.CouldNotStart, Files = []
        }.Execute(SandboxTestWorld.Administrator);

        var (_, message) = Assert.Single(await RunHook(world, world.Store.Written.Single(p => p.EventData is HostActionCompletedV1)));

        Assert.Equal(AgentQueueMessage.ResultKind, message.Kind);
        Assert.Equal(requestId, message.RequestId);
        Assert.Equal($"build couldNotStart n/a n/a /workspace/.sandbox/build_{requestId}/", message.Text);
    }

    [Fact]
    public async Task ASentMessageIsQueuedForTheAgent()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var publisher = new Publisher();
        await new SendSandboxMessageCommand(publisher, world.Projects)
        {
            ProjectId = world.ProjectId, SandboxId = world.SandboxId, Text = "Start"
        }.Execute(SandboxTestWorld.Administrator);

        var (queue, message) = Assert.Single(publisher.Sent);
        Assert.Empty(world.Store.EventsOf<SandboxMessageSentV1>());
        Assert.Equal(world.Agent.Id.Value, message.AgentId);
        Assert.Equal(AgentQueue.ForSandbox(world.SandboxId), queue);
        Assert.Equal((AgentQueueMessage.MessageKind, (Guid?)null, "Start"), (message.Kind, message.ThreadId, message.Text));
    }

    [Fact]
    public async Task AnAgentPullsAndAcknowledgesOnlyItsOwnQueue()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var queue = new FakePullQueue();
        var body = JsonSerializer.Serialize(
            new AgentQueueMessage(AgentQueueMessage.MessageKind, null, "hi", null), AgentQueueJson.Options);
        queue.Bodies[AgentQueue.NameFor(world.Agent.Id.Value)] = body;

        var pulled = Assert.Single(await new PullAgentMessagesQuery(queue) { WaitSeconds = 300 }.Execute(world.Agent));
        Assert.Equal(TimeSpan.FromSeconds(PullAgentMessagesQuery.MaxWaitSeconds), queue.LastWait);
        Assert.Empty(await new PullAgentMessagesQuery(queue).Execute(world.OtherAgent));
        Assert.True(await new AcknowledgeAgentMessageCommand(queue) { DeliveryId = pulled.DeliveryId }.Execute(world.Agent));
        Assert.False(await new AcknowledgeAgentMessageCommand(queue) { DeliveryId = pulled.DeliveryId }.Execute(world.OtherAgent));

        Assert.Equal(("message", "hi"), (pulled.Kind, pulled.Text));
    }

    [Fact]
    public async Task TheRunnerSeesSandboxesOfAutoCreateProjects()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var summaries = new StubProjectSummaries(world.ProjectId, Guid.NewGuid());

        var sandbox = Assert.Single(await new GetRunnerSandboxesQuery(summaries, world.Projects)
            .Execute(SandboxTestWorld.Administrator));

        Assert.Equal((world.ProjectId, world.SandboxId, world.Agent.Id.Value, SandboxTestWorld.RepositoryPath),
            (sandbox.ProjectId, sandbox.SandboxId, sandbox.AgentId, sandbox.RepositoryPath));
    }

    internal static async Task<List<(string Queue, AgentQueueMessage Message)>> RunHook(
        SandboxTestWorld world,
        EventPayload payload
    )
    {
        var outbox = new DeliveryOutbox();
        await new SandboxAgentQueueHook(outbox, world.Handler, world.Projects, world.Waiters).Execute(payload);
        return outbox.Messages
            .Select(message => (message.QueueName,
                JsonSerializer.Deserialize<AgentQueueMessage>(message.Body, AgentQueueJson.Options)!))
            .ToList();
    }

    [Fact]
    public async Task DoesNotRedirectUnknownThreads()
    {
        var world = await SandboxTestWorld.Create(false);
        var publisher = new Publisher();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new SendSandboxMessageCommand(publisher, world.Projects)
        {
            ProjectId = world.ProjectId, SandboxId = world.SandboxId, ThreadId = Guid.NewGuid(), Text = "Reply"
        }.Execute(SandboxTestWorld.Administrator));
        Assert.Empty(publisher.Sent);
    }

    [Fact]
    public async Task OnlyTheProvisionedSupervisorCanPullAndRegisterThreadsForItsSandbox()
    {
        var world = await SandboxTestWorld.Create(false);
        var keys = new SessionKeyProtector(new EphemeralDataProtectionProvider());
        await new IdentityModule.Application.Commands.SetAgentDelegationsCommand(world.Handler)
        {
            AgentId = world.Agent.Id.Value, Children = [world.OtherAgent.Id.Value]
        }.Execute(SandboxTestWorld.Administrator);
        var provision = new ProvisionSandboxCommand(world.Handler, world.Projects, keys)
        {
            ProjectId = world.ProjectId, SandboxId = world.SandboxId
        };
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => provision.Execute(world.Agent));
        var bundle = await provision.Execute(SandboxTestWorld.Administrator);
        Assert.Equal(2, bundle.AgentKeys.Count);
        Assert.True(keys.TryReadSupervisor(bundle.SupervisorKey, out var session));
        Assert.False(keys.TryUnprotect(bundle.SupervisorKey, out _));
        var supervisor = new Executor
        {
            Id = EventExecutor.FromDatabaseGuid(world.SandboxId), SandboxSession = session, IsSandboxSupervisor = true
        };
        var agent = new Executor { Id = world.Agent.Id, SandboxSession = session };
        var ready = new RegisterSandboxAgentsCommand(world.Handler, world.Projects) { AgentIds = [.. bundle.AgentKeys.Keys] };
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ready.Execute(agent));
        await ready.Execute(supervisor);
        var thread = Guid.NewGuid();
        var bind = new AssignSandboxThreadCommand(world.Handler, world.Projects)
        {
            ThreadId = thread, AgentId = world.OtherAgent.Id.Value
        };
        await bind.Execute(supervisor);
        await bind.Execute(supervisor);
        Assert.Single(world.Store.EventsOf<SandboxThreadAssignedV1>());
        var queue = new FakePullQueue();
        queue.Bodies[AgentQueue.ForSandbox(world.SandboxId)] = JsonSerializer.Serialize(
            new AgentQueueMessage("message", thread, "Hi", null) { AgentId = world.OtherAgent.Id.Value }, AgentQueueJson.Options);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new PullAgentMessagesQuery(queue).Execute(agent));
        var item = Assert.Single(await new PullAgentMessagesQuery(queue).Execute(supervisor));
        Assert.Equal(world.OtherAgent.Id.Value, item.AgentId);
        var ack = new AcknowledgeAgentMessageCommand(queue) { DeliveryId = item.DeliveryId };
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ack.Execute(agent));
        Assert.True(await ack.Execute(supervisor));
        await provision.Execute(SandboxTestWorld.Administrator);
        Assert.True(await world.Projects.HasSandbox(session!));
    }

    private sealed class Publisher : IQueuePublisher
    {
        public List<(string, AgentQueueMessage)> Sent { get; } = [];
        public Task Send(string queueName, string body, CancellationToken cancellationToken)
        {
            Sent.Add((queueName, JsonSerializer.Deserialize<AgentQueueMessage>(body, AgentQueueJson.Options)!));
            return Task.CompletedTask;
        }
    }

    private sealed class FakePullQueue : IPullQueue
    {
        private readonly Dictionary<string, PulledMessage> _inFlight = [];

        public Dictionary<string, string> Bodies { get; } = [];
        public TimeSpan LastWait { get; private set; }

        public Task<PulledMessage?> Pull(string queueName, TimeSpan wait, CancellationToken cancellationToken)
        {
            LastWait = wait;
            if (!_inFlight.ContainsKey(queueName) && Bodies.Remove(queueName, out var body))
                _inFlight[queueName] = new PulledMessage(Guid.NewGuid(), body);
            return Task.FromResult(_inFlight.GetValueOrDefault(queueName));
        }

        public Task<bool> Acknowledge(string queueName, Guid deliveryId, CancellationToken cancellationToken) =>
            Task.FromResult(_inFlight.TryGetValue(queueName, out var message) && message.DeliveryId == deliveryId
                && _inFlight.Remove(queueName));

        public Task<bool> Reject(string queueName, Guid deliveryId, CancellationToken cancellationToken) =>
            Acknowledge(queueName, deliveryId, cancellationToken);
    }

    internal sealed class StubProjectSummaries(params Guid[] projectIds) : IPolicyProjectSummaryRepository
    {
        public Task<List<PolicyProjectSummary>> List() =>
            Task.FromResult(projectIds.Select(id => new PolicyProjectSummary(id, "Project", [])).ToList());

        public Task<PolicyProjectSummary?> GetByName(string name, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<PolicyProjectSummarySearchResult> Search(
            int page, int pageSize, string? search, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<List<Guid>> GetSkillIds(Guid projectId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
