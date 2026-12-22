using ProjectModule.Application;
using System.Text.Json;
using MemoryModule.Domain.Events;
using MemoryModule.Domain;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Core.Interfaces;
using EventSourcing.Core.Providers;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Domain;
using IdentityModule.Domain.Events;
using Microsoft.Extensions.DependencyInjection;
using ProjectModule.Application.Commands;
using ProjectModule.Application.Models;
using ProjectModule.Domain;
using ProjectModule.Shared;
using SandboxModule.Application.DTOs;
using SandboxModule.Shared;
using SharedModule.Constants;

namespace SandboxModule.Application.Tests;

/// <summary>An in-memory event store with a project, an agent allowed to run "build", and a sandbox.</summary>
internal sealed class SandboxTestWorld
{
    public const string RepositoryPath = "/repo/one";

    public const string BuildLua = """
        function build(args, ctx)
          if args.target == "nope" then return nil, "That target is not allowed" end
          return { shell = "bash", script = "dotnet build " .. quote_bash(args.target) }
        end
        """;

    private static readonly object RegistrationLock = new();
    private static bool _typesRegistered;

    public static readonly Executor Administrator = new()
    {
        Id = EventExecutor.FromDatabaseGuid(Guid.NewGuid()),
        IsAdministrator = true
    };

    public InMemoryEventStore Store { get; } = new();
    public StateMachineHandler Handler { get; }
    public SandboxProjects Projects { get; }
    public HostActionWaiters Waiters { get; } = new(TimeProvider.System);
    public FakeQueues Queues { get; } = new();
    public Guid ProjectId { get; private set; }
    public Executor Agent { get; private set; } = null!;
    public Executor OtherAgent { get; private set; } = null!;
    public Guid SandboxId { get; private set; }

    private SandboxTestWorld()
    {
        RegisterTypesOnce();
        var definitions = new YamlStateMachineDefinitionProvider(Path.Combine(AppContext.BaseDirectory, "StateMachines"));
        Handler = new StateMachineHandler(
            new StateCalculator(new OrderNumberHelper(), new StateDataProvider(),
                new EventValidatorProvider(definitions), definitions),
            Store);
        Projects = new SandboxProjects(Handler);
    }

    public static async Task<SandboxTestWorld> Create(
        bool interrupt,
        string toolResponse = "",
        string resultMessage = "",
        bool autoCompact = true,
        string description = ""
    )
    {
        var world = new SandboxTestWorld();
        var created = (ProjectCreatedCommandResult)await new CreateProjectCommand(world.Handler)
        {
            ProjectName = "Sandbox project",
            ProjectDescription = "Sandbox tests.",
            RepositoryPaths = [RepositoryPath]
        }.WithUserOrigin().Execute(Administrator);
        world.ProjectId = created.ProjectId;

        world.Agent = await world.CreateAgent("codex");
        world.OtherAgent = await world.CreateAgent("other");
        var permission = ((ProjectPermissionAddedCommandResult)await new AddProjectPermissionCommand(world.Handler)
        {
            ProjectId = world.ProjectId, Key = "sandbox.build"
        }.Execute(Administrator)).PermissionId;
        await new SetProjectUserPermissionsCommand(world.Handler)
        {
            ProjectId = world.ProjectId, UserId = world.Agent.Id.Value, PermissionIds = [permission]
        }.Execute(Administrator);
        await new AddHostActionCommand(world.Handler)
        {
            ProjectId = world.ProjectId, Name = "build", Description = description, PermissionId = permission,
            LuaScript = BuildLua,
            ArgsSchema = """{"type":"object","properties":{"target":{"type":"string"}},"required":["target"]}""",
            Weight = ActionWeight.Heavy, TimeoutMinutes = 5, AutoCompact = autoCompact,
            Interrupt = interrupt, ToolResponse = toolResponse, ResultMessage = resultMessage
        }.WithUserOrigin().Execute(Administrator);
        await new SetSandboxCoordinatorCommand(world.Handler)
        {
            ProjectId = world.ProjectId, CoordinatorAgentId = world.Agent.Id.Value
        }.WithUserOrigin().Execute(Administrator);
        world.SandboxId = ((SandboxAddedCommandResult)await new AddSandboxCommand(world.Handler)
        {
            ProjectId = world.ProjectId, AgentId = world.Agent.Id.Value, RepositoryPath = RepositoryPath
        }.WithUserOrigin().Execute(Administrator)).SandboxId;
        await new SetSandboxAutoCreateCommand(world.Handler) { ProjectId = world.ProjectId, Enabled = true }
            .WithUserOrigin().Execute(Administrator);

        return world;
    }

    public Commands.RequestHostActionCommand Request(string args, string action = "build") =>
        new(Queues, Projects, Waiters, new AgentQueueSender(Queues, Projects))
        {
            Action = action,
            Args = args,
            RepositoryPath = RepositoryPath,
            SessionId = Guid.Parse("55555555-5555-5555-5555-555555555555")
        };

    /// <summary>The runs queued for the test repository, not taken by a runner yet.</summary>
    public List<HostActionRequestDto> QueuedRuns() =>
        Queues.Bodies(HostActionQueue.ForRepository(RepositoryPath))
            .Select(body => JsonSerializer.Deserialize<HostActionRequestDto>(body, AgentQueueJson.Options)!)
            .ToList();

    public Commands.CompleteHostActionRequestCommand Complete(HostActionRequestDto request) =>
        new(Waiters, new AgentQueueSender(Queues, Projects)) { Request = request };

    public Task SetModel(Executor agent, string model, string reasoning) =>
        Handler.ExecuteEvents(EventPayload.Create(Administrator.Id, AggregateId.FromDatabaseGuid(agent.Id.Value),
            StateMachineIds.Identity, new AgentModelSetV1(model, reasoning)));

    private async Task<Executor> CreateAgent(string userName)
    {
        var agentId = AggregateId.New();
        await Handler.ExecuteEvents(EventPayload.Create(Administrator.Id, agentId,
            StateMachineIds.Identity, new AgentCreatedV1(userName, userName, false, [])));
        return new Executor { Id = EventExecutor.FromDatabaseGuid(agentId.Value) };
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
                typeof(AccountStateData).Assembly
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
                StateMachineIds.Memory => new MemoryStateData(aggregateId),
                StateMachineIds.SessionAggregateMap => new SessionAggregateMapStateData(aggregateId),
                StateMachineIds.RepositoryToProjectMap => new RepositoryToProjectMapStateData(aggregateId),
                StateMachineIds.AgentCoordination => new AgentCoordinationStateData(aggregateId),
                StateMachineIds.Identity => new AccountStateData(aggregateId),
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
    public SandboxId? ConcurrentAssignment { get; set; }

    public Task Write(Dictionary<AggregateId, StateInfo> stateInfos) =>
        Write(stateInfos.Values.ToList());

    public Task Write(List<StateInfo> stateInfos)
    {
        foreach (var payload in stateInfos.SelectMany(stateInfo => stateInfo.LastExecutedPayloads))
        {
            if (ConcurrentAssignment is { } sandbox && payload.EventData is MemorySandboxAssignedV1)
            {
                ConcurrentAssignment = null;
                var id = payload.EventExecutionInfo.AggregateId;
                var winner = EventPayload.Create(SandboxTestWorld.Administrator.Id, id, StateMachineIds.Memory,
                    new MemorySandboxAssignedV1(new ProjectId(Guid.NewGuid()), sandbox));
                winner.EventExecutionInfo.OrderNumber = payload.EventExecutionInfo.OrderNumber;
                _events[id].Add(winner);
                throw new InvalidOperationException("Another assignment won the write.");
            }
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

    public List<IEvent> EventsOf<TEvent>() where TEvent : IEvent =>
        Written.Select(payload => payload.EventData).OfType<TEvent>().Cast<IEvent>().ToList();
}
