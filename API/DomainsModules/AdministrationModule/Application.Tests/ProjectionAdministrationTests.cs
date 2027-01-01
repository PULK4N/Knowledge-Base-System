using ActionModule.Shared.Models;
using AdministrationModule.Application.Commands;
using AdministrationModule.Application.Commands.UniqueConstraints;
using AdministrationModule.Application.Persistence;
using AdministrationModule.Application.Queries;
using EventSourcing.Core;
using EventSourcing.Core.Interfaces;
using EventSourcing.Core.Models;
using EventSourcing.Core.Providers;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using Shared.Interfaces;
using SharedModule.DistributedMessaging.Projections;
using Xunit;

namespace AdministrationModule.Application.Tests;

public sealed class ProjectionAdministrationTests
{
    private static readonly Executor Executor =
        new()
        {
            Id = EventExecutor.FromDatabaseGuid(
                Guid.Parse(
                    "11111111-1111-1111-1111-111111111111"
                )
            ),
            IsAdministrator = true
        };

    [Fact]
    public async Task Clear_embedding_cache_returns_deleted_entry_count()
    {
        var repository = new StubEmbeddingCacheAdministrationRepository(7);
        var command = new ClearEmbeddingCacheCommand(repository);

        var deletedCount = await command.Execute(Executor);

        Assert.Equal(7, deletedCount);
        Assert.True(repository.WasCleared);
    }

    [Fact]
    public async Task List_returns_only_state_machines_with_projections()
    {
        var query = new ListProjectionGroupsQuery(
            new StubDefinitionProvider(
                new StateMachineDefinition
                {
                    Id = "skills-state-machine",
                    Projections =
                    [
                        "SkillSummaryProjector",
                        "SkillSearchProjector"
                    ]
                },
                new StateMachineDefinition
                {
                    Id = "general-policies-state-machine",
                    Events = new Dictionary<
                        string,
                        StateMachineEventDefinition
                    >
                    {
                        ["GeneralPolicyAddedV1"] = new()
                        {
                            Projections =
                            [
                                "GeneralPolicyTextProjector"
                            ]
                        },
                        ["GeneralPolicyUpdatedV1"] = new()
                        {
                            Projections =
                            [
                                "GeneralPolicyTextProjector"
                            ]
                        }
                    }
                },
                new StateMachineDefinition
                {
                    Id = "without-projections"
                }
            )
        );

        var groups = await query.Execute(Executor);

        Assert.Collection(
            groups,
            group =>
            {
                Assert.Equal(
                    "general-policies-state-machine",
                    group.StateMachineId
                );
                Assert.Equal(
                    ["GeneralPolicyTextProjector"],
                    group.ProjectionNames
                );
            },
            group =>
            {
                Assert.Equal(
                    "skills-state-machine",
                    group.StateMachineId
                );
                Assert.Equal(
                    [
                        "SkillSearchProjector",
                        "SkillSummaryProjector"
                    ],
                    group.ProjectionNames
                );
            }
        );
    }

    [Fact]
    public async Task Replay_asks_for_every_projector_of_each_aggregate_without_sending_its_last_event()
    {
        const string stateMachineId = "skills-state-machine";
        var first = CreatePayload(
            stateMachineId,
            "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
            4
        );
        var second = CreatePayload(
            stateMachineId,
            "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
            7
        );
        var repository = new StubReplayRepository([first, second]);
        var outbox = new CapturingOutbox();
        var checkpoints = new RecordingCheckpointCache();
        var command = new QueueProjectionReplayCommand(
            new StubDefinitionProvider(
                new StateMachineDefinition
                {
                    Id = stateMachineId,
                    Projections = ["SkillSummaryProjector"]
                }
            ),
            repository,
            outbox,
            checkpoints
        )
        {
            StateMachineId = stateMachineId
        };

        var result = await command.Execute(Executor);

        Assert.Equal("Queued", result.Status);
        Assert.Equal(stateMachineId, Assert.Single(checkpoints.Invalidated));
        Assert.Equal(2, result.QueuedAggregateCount);
        Assert.Equal(stateMachineId, repository.StateMachineId);
        Assert.Collection(
            outbox.StateInfos
                .OrderBy(stateInfo => stateInfo.CurrentOrderNumber),
            stateInfo => AssertRefresh(first, stateInfo),
            stateInfo => AssertRefresh(second, stateInfo)
        );

        static void AssertRefresh(EventPayload lastEvent, StateInfo stateInfo)
        {
            var payload = Assert.Single(stateInfo.LastExecutedPayloads);
            Assert.Equal(lastEvent.EventExecutionInfo.AggregateId, payload.EventExecutionInfo.AggregateId);
            Assert.Equal(
                ["SkillSummaryProjector"],
                Assert.IsType<ProjectionRefreshRequested>(payload.EventData).ProjectorNames);
        }
    }

    [Fact]
    public async Task Run_executes_an_unconfigured_projection_for_one_aggregate()
    {
        const string stateMachineId = "skills-state-machine";
        var aggregateId = AggregateId.FromDatabaseGuid(
            Guid.Parse(
                "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"
            )
        );
        var definitionProvider = new StubDefinitionProvider(
            new StateMachineDefinition
            {
                Id = stateMachineId
            }
        );
        var history = new List<EventPayload>
        {
            CreatePayload(stateMachineId, aggregateId.Value.ToString(), 1),
            CreatePayload(stateMachineId, aggregateId.Value.ToString(), 2)
        };
        var projector = new CapturingProjector();
        var command = new RunProjectionCommand(
            new StubReplayRepository([]),
            new StubEventStore(
                new Dictionary<AggregateId, List<EventPayload>>
                {
                    [aggregateId] = history
                }
            ),
            CreateStateCalculator(definitionProvider),
            [projector]
        )
        {
            ProjectionName = nameof(CapturingProjector),
            AggregateId = aggregateId.Value
        };

        var result = await command.Execute(Executor);

        Assert.NotNull(result);
        Assert.Equal("Completed", result!.Status);
        Assert.Equal(1, result.ProcessedAggregateCount);
        var stateInfo = Assert.Single(projector.StateInfos);
        Assert.Equal(aggregateId, stateInfo.AggregateId);
        Assert.Equal(2u, stateInfo.CurrentOrderNumber);
    }

    [Fact]
    public async Task Run_executes_an_unconfigured_projection_for_every_state_machine_aggregate()
    {
        const string stateMachineId = "skills-state-machine";
        var first = CreatePayload(
            stateMachineId,
            "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
            1
        );
        var second = CreatePayload(
            stateMachineId,
            "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
            1
        );
        var definitionProvider = new StubDefinitionProvider(
            new StateMachineDefinition
            {
                Id = stateMachineId
            }
        );
        var repository = new StubReplayRepository([first, second]);
        var projector = new CapturingProjector();
        var command = new RunProjectionCommand(
            repository,
            new StubEventStore(
                new Dictionary<AggregateId, List<EventPayload>>
                {
                    [first.EventExecutionInfo.AggregateId] = [first],
                    [second.EventExecutionInfo.AggregateId] = [second]
                }
            ),
            CreateStateCalculator(definitionProvider),
            [projector]
        )
        {
            ProjectionName = nameof(CapturingProjector),
            StateMachineId = stateMachineId
        };

        var result = await command.Execute(Executor);

        Assert.NotNull(result);
        Assert.Equal(2, result!.ProcessedAggregateCount);
        Assert.Equal(stateMachineId, repository.StateMachineId);
        Assert.Equal(2, projector.StateInfos.Count);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(
        "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
        "skills-state-machine"
    )]
    public async Task Run_requires_exactly_one_replay_scope(
        string? aggregateId,
        string? stateMachineId
    )
    {
        var definitionProvider = new StubDefinitionProvider(
            new StateMachineDefinition
            {
                Id = "skills-state-machine",
                Projections = [nameof(CapturingProjector)]
            }
        );
        var command = new RunProjectionCommand(
            new StubReplayRepository([]),
            new StubEventStore(
                new Dictionary<AggregateId, List<EventPayload>>()
            ),
            CreateStateCalculator(definitionProvider),
            [new CapturingProjector()]
        )
        {
            ProjectionName = nameof(CapturingProjector),
            AggregateId = aggregateId is null
                ? null
                : Guid.Parse(aggregateId),
            StateMachineId = stateMachineId
        };

        Assert.False(await command.CanExecute(Executor));
    }

    private static EventPayload CreatePayload(
        string stateMachineId,
        string aggregateId,
        uint orderNumber
    )
    {
        var payload = EventPayload.Create(
            Executor.Id,
            AggregateId.FromDatabaseGuid(
                Guid.Parse(aggregateId)
            ),
            stateMachineId,
            new ProjectionReplayTestEvent()
        );
        payload.EventExecutionInfo.OrderNumber = orderNumber;

        return payload;
    }

    private static StateCalculator CreateStateCalculator(
        IStateMachineDefinitionProvider definitionProvider
    ) =>
        new(
            new OrderNumberHelper(),
            new StubStateDataProvider(),
            new StubEventValidatorProvider(),
            definitionProvider
        );


    [Fact]
    public async Task AdministrationCommands_AreForTheAdministratorOnly()
    {
        // IsAuthorized only looks at the executor, so the commands need no dependencies here.
        List<Func<Executor, Task<bool>>> isAuthorized =
        [
            new ClearEmbeddingCacheCommand(null!).IsAuthorized,
            new QueueProjectionReplayCommand(null!, null!, null!, null!) { StateMachineId = "skills-state-machine" }.IsAuthorized,
            new RunProjectionCommand(null!, null!, null!, []) { ProjectionName = "projector" }.IsAuthorized,
            new RequeueIncompleteOutboxPayloadsCommand(null!).IsAuthorized,
            new RequeueOutboxPayloadCommand(null!) { OutboxPayloadId = 1 }.IsAuthorized,
            new RebuildUniqueConstraintsCommand(null!, null!) { StateMachineId = "skills-state-machine" }.IsAuthorized
        ];
        var agent = new Executor { Id = EventExecutor.FromDatabaseGuid(Guid.NewGuid()), Permissions = [new Permission("skills.write")] };
        var administrator = new Executor { Id = EventExecutor.FromDatabaseGuid(Guid.NewGuid()), IsAdministrator = true };

        foreach (var check in isAuthorized)
        {
            Assert.False(await check(agent));
            Assert.True(await check(administrator));
        }
    }

    private sealed class StubDefinitionProvider(
        params StateMachineDefinition[] definitions
    ) : IStateMachineDefinitionProvider
    {
        private readonly List<StateMachineDefinition> _definitions =
            definitions.ToList();

        public StateMachineDefinition Get(string stateMachineId) =>
            _definitions.Single(
                definition => definition.Id == stateMachineId
            );

        public IReadOnlyCollection<StateMachineDefinition> GetAll() =>
            _definitions;
    }

    private sealed class StubReplayRepository(
        List<EventPayload> lastEvents
    ) : IProjectionReplayRepository
    {
        public string? StateMachineId { get; private set; }

        public Task<List<EventPayload>> GetLastEvents(
            string stateMachineId
        )
        {
            StateMachineId = stateMachineId;
            return Task.FromResult(lastEvents);
        }
    }

    private sealed class StubEventStore(
        Dictionary<AggregateId, List<EventPayload>> histories
    ) : IEventStore
    {
        public Task<Dictionary<AggregateId, List<EventPayload>>> GetEvents(
            List<AggregateId> aggregateIds
        ) =>
            Task.FromResult(
                aggregateIds.ToDictionary(
                    aggregateId => aggregateId,
                    aggregateId => histories.GetValueOrDefault(
                        aggregateId,
                        []
                    )
                )
            );

        public Task Write(List<StateInfo> stateInfos) =>
            throw new NotSupportedException();
    }

    private sealed class CapturingProjector : IProjector
    {
        public List<StateInfo> StateInfos { get; private set; } = [];

        public Task Update(List<StateInfo> stateInfo)
        {
            StateInfos = stateInfo;
            return Task.CompletedTask;
        }
    }

    private sealed class StubStateDataProvider : IStateDataProvider
    {
        public object GetStateDataByStateMachine(
            string stateMachineId,
            AggregateId aggregateId
        ) =>
            new object();
    }

    private sealed class StubEventValidatorProvider
        : IEventValidatorProvider
    {
        public List<IPreEventValidator>
            GetPreEventStateValidators(EventPayload payload) =>
            new List<IPreEventValidator>();

        public List<IPostEventValidator>
            GetPostEventStateValidators(EventPayload payload) =>
            new List<IPostEventValidator>();
    }

    private sealed class CapturingOutbox : IOutbox
    {
        public List<StateInfo> StateInfos { get; private set; } = [];

        public Task Write(
            Dictionary<AggregateId, StateInfo> stateInfos
        )
        {
            StateInfos = stateInfos.Values.ToList();
            return Task.CompletedTask;
        }

        public Task<MessagePayload?> ReadNext(
            CancellationToken cancellationToken = default
        ) =>
            throw new NotSupportedException();

        public Task UpdateCompleted(long id) =>
            throw new NotSupportedException();

        public Task UpdateFailed(long id, string errorMessage) =>
            throw new NotSupportedException();
    }

    private sealed class ProjectionReplayTestEvent : IEvent
    {
        public object Apply(
            object stateData,
            EventExecutionInfo eventExecutionInfo
        ) =>
            stateData;
    }
    private sealed class RecordingCheckpointCache : IProjectionCheckpointCache
    {
        public List<string> Invalidated { get; } = [];

        public Task<ProjectionCheckpoint> Get(
            string stateMachineId, AggregateId aggregateId, List<string> projectorNames,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task Record(
            ProjectionCheckpoint checkpoint, uint orderNumber,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task Invalidate(string stateMachineId, CancellationToken cancellationToken = default)
        {
            Invalidated.Add(stateMachineId);
            return Task.CompletedTask;
        }
    }

    private sealed class StubEmbeddingCacheAdministrationRepository(
        int deletedCount
    ) : IEmbeddingCacheAdministrationRepository
    {
        public bool WasCleared { get; private set; }

        public Task<int> Clear(
            CancellationToken cancellationToken = default
        )
        {
            WasCleared = true;
            return Task.FromResult(deletedCount);
        }
    }

}
