using System.Text.Json;
using ActionModule.Shared.Models;
using TaskModule.Application.Hooks;
using TaskModule.Domain;
using TaskModule.Domain.Events;
using TaskModule.Shared;
using EventSourcing.Core;
using EventSourcing.Core.Interfaces;
using EventSourcing.Core.Providers;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Application.Commands;
using IdentityModule.Domain;
using IdentityModule.Domain.Events;
using IdentityModule.Shared;
using MemoryModule.Application.Commands;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using Microsoft.Extensions.DependencyInjection;
using ProjectModule.Application.Commands;
using ProjectModule.Application.Models;
using ProjectModule.Domain;
using ProjectModule.Shared;
using SandboxModule.Application.DTOs;
using SharedModule.Constants;
using SharedModule.DistributedMessaging.Publishing;

namespace TaskModule.Application.Tests;

/// <summary>
/// An in-memory event store with a project whose coordinator "lead" may delegate to "worker",
/// one sandbox, and a coordinator session in it. Hooks run when <see cref="RunHooks"/> is called.
/// </summary>
internal sealed class AgentTaskTestWorld
{
    private static readonly object RegistrationLock = new();
    private static bool _typesRegistered;

    public static readonly Executor Administrator = new()
    {
        Id = EventExecutor.FromDatabaseGuid(Guid.NewGuid()),
        IsAdministrator = true
    };

    /// <summary>State machines of modules that build on tasks, set by their own test projects.</summary>
    public static Dictionary<string, Func<AggregateId, object>> OtherStateData { get; } = [];

    private int _hooksRunUntil;

    public InMemoryEventStore Store { get; } = new();
    public StateMachineHandler Handler { get; }
    public TaskReader Reader { get; }
    public CallerSessions Callers { get; }
    public DelegationTargets Targets { get; }
    public List<AgentQueueMessage> Sent { get; } = [];
    /// <summary>Scripts queued for the host runner, with the queue each one went to.</summary>
    public List<(string Queue, HostActionRequestDto Request)> QueuedScripts { get; } = [];
    public ProjectId ProjectId { get; private set; }
    public SandboxId SandboxId { get; private set; }
    public Guid LeadId { get; private set; }
    public Guid WorkerId { get; private set; }
    public Executor Lead => Agent(LeadId);
    public Executor Worker => Agent(WorkerId);
    public Executor Supervisor => new()
    {
        Id = EventExecutor.FromDatabaseGuid(SandboxId.Value),
        SandboxSession = new SandboxSession(ProjectId, SandboxId),
        IsSandboxSupervisor = true
    };
    public Guid LeadThread { get; } = Guid.NewGuid();

    private AgentTaskTestWorld()
    {
        RegisterTypesOnce();
        var definitions = new YamlStateMachineDefinitionProvider(Path.Combine(AppContext.BaseDirectory, "StateMachines"));
        Handler = new StateMachineHandler(
            new StateCalculator(new OrderNumberHelper(), new StateDataProvider(),
                new EventValidatorProvider(definitions), definitions),
            Store);
        Reader = new TaskReader(Handler);
        Callers = new CallerSessions(Reader);
        Targets = new DelegationTargets(Handler, Reader);
    }

    public static async Task<AgentTaskTestWorld> Create()
    {
        var world = new AgentTaskTestWorld();
        world.ProjectId = new ProjectId(((ProjectCreatedCommandResult)await new CreateProjectCommand(world.Handler)
        {
            ProjectName = "Agent tasks", ProjectDescription = "Agent task tests.", RepositoryPaths = ["/repo"]
        }.WithUserOrigin().Execute(Administrator)).ProjectId);
        var leadId = world.LeadId = await world.CreateAgent("lead");
        var workerId = world.WorkerId = await world.CreateAgent("worker");
        await new SetSandboxCoordinatorCommand(world.Handler)
        {
            ProjectId = world.ProjectId.Value, CoordinatorAgentId = leadId
        }.WithUserOrigin().Execute(Administrator);
        world.SandboxId = new SandboxId(((SandboxAddedCommandResult)await new AddSandboxCommand(world.Handler)
        {
            ProjectId = world.ProjectId.Value, AgentId = leadId, RepositoryPath = "/repo"
        }.WithUserOrigin().Execute(Administrator)).SandboxId);
        await new SetAgentDelegationsCommand(world.Handler) { AgentId = leadId, Children = [workerId] }
            .Execute(Administrator);

        await new RecordCodexCommentaryCommand(world.Handler)
        {
            ThreadId = new ThreadId(world.LeadThread), PromptId = new PromptId(Guid.NewGuid()), ItemId = "1", Text = "Planning"
        }.Execute(world.Lead);
        world._hooksRunUntil = world.Store.Written.Count;
        return world;
    }

    private Executor Agent(Guid agentId) => new()
    {
        Id = EventExecutor.FromDatabaseGuid(agentId),
        SandboxSession = new SandboxSession(ProjectId, SandboxId),
        Permissions = [Permissions.MemoryWrite]
    };

    public async Task<MemoryStateData> Session(Guid threadId) => (await Reader.Session(threadId))!;

    public async Task<TaskStateData> GetTaskStateData(Guid rootTaskId) =>
        await Reader.GetTaskStateData(new TaskId(rootTaskId));

    /// <summary>Records a Codex hook in the thread's session: a user prompt, or the final assistant response.</summary>
    public async Task Hook(Guid threadId, string text, bool assistant)
    {
        var session = await Session(threadId);
        var payload = JsonSerializer.SerializeToElement(new Dictionary<string, string>
        {
            [assistant ? PromptHookPayload.AssistantMessagePropertyName : PromptHookPayload.PromptPropertyName] = text
        });
        await Handler.ExecuteEvents(EventPayload.Create(session.AgentId is { } agentId
                ? EventExecutor.FromDatabaseGuid(agentId.Value)
                : Administrator.Id,
            session.Id, StateMachineIds.Memory,
            new CodexPromptHookRecordedV1(session.ThreadId, new PromptId(Guid.NewGuid()),
                assistant ? "Stop" : "UserPromptSubmit", payload)));
    }

    /// <summary>Runs the agent task hooks for every event written since the last run, as the outbox would.</summary>
    public async Task RunHooks()
    {
        while (_hooksRunUntil < Store.Written.Count)
        {
            var payload = Store.Written[_hooksRunUntil++];
            var outbox = new DeliveryOutbox();
            IEventHook? hook = payload.EventData switch
            {
                CodexPromptHookRecordedV1 => new AgentTaskSessionHook(Handler, Reader),
                IEvent when payload.EventExecutionInfo.StateMachineId == StateMachineIds.Tasks =>
                    new AgentTaskQueueHook(Reader, outbox),
                _ => null
            };
            if (hook is null)
                continue;
            await hook.Execute(payload);
            if (payload.EventData is TaskStepStartedV1)
                await QueueScripts(payload);
            Sent.AddRange(outbox.Messages.Select(message =>
                JsonSerializer.Deserialize<AgentQueueMessage>(message.Body, AgentQueueJson.Options)!));
        }
    }

    /// <summary>The step's script hook alone, as a repeated delivery would run it.</summary>
    public async Task QueueScripts(EventPayload stepStarted)
    {
        var outbox = new DeliveryOutbox();
        await new ScriptTaskQueueHook(Reader, outbox).Execute(stepStarted);
        QueuedScripts.AddRange(outbox.Messages.Select(message => (message.QueueName,
            JsonSerializer.Deserialize<HostActionRequestDto>(message.Body, AgentQueueJson.Options)!)));
    }

    private async Task<Guid> CreateAgent(string userName)
    {
        var agentId = AggregateId.New();
        await Handler.ExecuteEvents(EventPayload.Create(Administrator.Id, agentId,
            StateMachineIds.Identity, new AgentCreatedV1(userName, userName, false, [])));
        return agentId.Value;
    }

    private static void RegisterTypesOnce()
    {
        lock (RegistrationLock)
        {
            if (_typesRegistered)
                return;
            DatabaseFriendlyGuidGenerator.SetDefaultGuidGenerationDatabase(UUIDNext.Database.PostgreSql);
            new ServiceCollection().RegisterEventSourcingCore(
                typeof(ProjectStateData).Assembly,
                typeof(MemoryStateData).Assembly,
                typeof(AccountStateData).Assembly,
                typeof(TaskStateData).Assembly
            );
            _typesRegistered = true;
        }
    }

    private sealed class StateDataProvider : IStateDataProvider
    {
        public object GetStateDataByStateMachine(string stateMachineId, AggregateId aggregateId) =>
            stateMachineId switch
            {
                StateMachineIds.Project => new ProjectStateData(aggregateId),
                StateMachineIds.RepositoryToProjectMap => new RepositoryToProjectMapStateData(aggregateId),
                StateMachineIds.Memory => new MemoryStateData(aggregateId),
                StateMachineIds.SessionAggregateMap => new SessionAggregateMapStateData(aggregateId),
                StateMachineIds.AgentCoordination => new AgentCoordinationStateData(aggregateId),
                StateMachineIds.Identity => new AccountStateData(aggregateId),
                StateMachineIds.Tasks => new TaskStateData(aggregateId),
                _ when OtherStateData.TryGetValue(stateMachineId, out var create) => create(aggregateId),
                _ => throw new InvalidOperationException($"Unknown state machine '{stateMachineId}'.")
            };
    }
}

internal static class ProjectCommandExtensions
{
    public static ProjectCommand WithUserOrigin(this ProjectCommand command)
    {
        command.UseUserOrigin();
        return command;
    }
}

internal sealed class InMemoryEventStore : IEventStoreWithOutbox, IEventStore
{
    private readonly Dictionary<AggregateId, List<EventPayload>> _events = [];

    public List<EventPayload> Written { get; } = [];
    public List<List<EventPayload>> Batches { get; } = [];

    public Task Write(Dictionary<AggregateId, StateInfo> stateInfos) => Write(stateInfos.Values.ToList());

    public Task Write(List<StateInfo> stateInfos)
    {
        var batch = stateInfos.SelectMany(stateInfo => stateInfo.LastExecutedPayloads).ToList();
        Batches.Add(batch);
        foreach (var payload in batch)
        {
            if (!_events.TryGetValue(payload.EventExecutionInfo.AggregateId, out var events))
                _events[payload.EventExecutionInfo.AggregateId] = events = [];
            events.Add(payload);
            Written.Add(payload);
        }
        return Task.CompletedTask;
    }

    public Task<Dictionary<AggregateId, List<EventPayload>>> GetEvents(List<AggregateId> aggregateIds) =>
        Task.FromResult(aggregateIds.ToDictionary(
            aggregateId => aggregateId,
            aggregateId => _events.TryGetValue(aggregateId, out var events) ? events.ToList() : []));
}
