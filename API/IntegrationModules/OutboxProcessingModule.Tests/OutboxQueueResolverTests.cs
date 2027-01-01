using EventSourcing.Core.Models;
using EventSourcing.Persistence.Models;
using EventSourcing.Persistence.Serialization;
using EventSourcing.Shared.Exceptions;
using OutboxProcessingModule.Application;
using SharedModule.DistributedMessaging.Projections;
using Microsoft.Extensions.DependencyInjection;

namespace OutboxProcessingModule.Tests;

public sealed class OutboxQueueResolverTests
{
    private const string StateMachineId = "skills-state-machine";
    private const string EventName = "SkillCreatedV1";

    private const string ProjectionsQueue =
        "knowledge-base.skills-state-machine.projections";
    private const string HooksQueue =
        "knowledge-base.skills-state-machine.hooks";

    public static TheoryData<StateMachineDefinition, List<HandlerDelivery>> RoutingCases() => new()
    {
        {
            TestData.Definition(
                StateMachineId,
                projections: [ "SkillSummaryProjector" ],
                events: new Dictionary<string, StateMachineEventDefinition>
                {
                    [EventName] = TestData.Event()
                }
            ),
            [ new HandlerDelivery(ProjectionsQueue, "SkillSummaryProjector") ]
        },
        {
            TestData.Definition(
                StateMachineId,
                events: new Dictionary<string, StateMachineEventDefinition>
                {
                    [EventName] = TestData.Event(
                        projections: [ "SkillSearchProjector" ])
                }
            ),
            [ new HandlerDelivery(ProjectionsQueue, "SkillSearchProjector") ]
        },
        {
            TestData.Definition(
                StateMachineId,
                projections: [ "SkillSummaryProjector" ],
                events: new Dictionary<string, StateMachineEventDefinition>
                {
                    [EventName] = TestData.Event(hooks: [ "NotifySkillHook" ])
                }
            ),
            [ new HandlerDelivery(ProjectionsQueue, "SkillSummaryProjector"), new HandlerDelivery(HooksQueue, "NotifySkillHook") ]
        },
        {
            TestData.Definition(
                StateMachineId,
                events: new Dictionary<string, StateMachineEventDefinition>
                {
                    [EventName] = TestData.Event(hooks: [ "NotifySkillHook" ])
                }
            ),
            [ new HandlerDelivery(HooksQueue, "NotifySkillHook") ]
        },
        {
            TestData.Definition(
                StateMachineId,
                events: new Dictionary<string, StateMachineEventDefinition>
                {
                    [EventName] = TestData.Event()
                }
            ),
            [ ]
        },
        {
            TestData.Definition(StateMachineId),
            [ ]
        },
        {
            TestData.Definition(
                StateMachineId,
                projections: [ "SkillSummaryProjector", "SkillListProjector" ],
                events: new Dictionary<string, StateMachineEventDefinition>
                {
                    [EventName] = TestData.Event(hooks: [ "NotifySkillHook", "IndexSkillHook" ])
                }
            ),
            [
                new HandlerDelivery(ProjectionsQueue, "SkillSummaryProjector"),
                new HandlerDelivery(ProjectionsQueue, "SkillListProjector"),
                new HandlerDelivery(HooksQueue, "NotifySkillHook"),
                new HandlerDelivery(HooksQueue, "IndexSkillHook")
            ]
        }
    };

    [Theory]
    [MemberData(nameof(RoutingCases))]
    public async Task EveryDeclaredProjectorAndHookGetsItsOwnDelivery(
        StateMachineDefinition definition,
        List<HandlerDelivery> expected
    )
    {
        var row = TestData.Row(TestData.ExecutionInfo(StateMachineId, EventName));

        Assert.Equal(expected, await Deliveries(row, definition));
    }

    [Fact]
    public async Task ARefreshRequestReachesOnlyTheProjectorsItNames()
    {
        var definition = TestData.Definition(
            StateMachineId,
            projections: [ "SkillSummaryProjector", "SkillSearchProjector" ],
            events: new Dictionary<string, StateMachineEventDefinition>
            {
                [EventName] = TestData.Event(hooks: [ "NotifySkillHook" ])
            });
        var row = TestData.Row(
            TestData.ExecutionInfo(StateMachineId, nameof(ProjectionRefreshRequested)));
        row.SerializedEventData = EventJsonSerializer.SerializeRuntimeObject(
            new ProjectionRefreshRequested([ "SkillSearchProjector" ]));

        Assert.Equal(
            [ new HandlerDelivery(ProjectionsQueue, "SkillSearchProjector") ],
            await Deliveries(row, definition));
    }

    [Fact]
    public async Task AnUnknownStateMachineFailsTheWholeSet()
    {
        var row = TestData.Row(TestData.ExecutionInfo("missing-state-machine", EventName));

        await Assert.ThrowsAsync<StateMachineNotRegisteredException>(() => Deliveries(row));
    }

    [Fact]
    public async Task EveryRowKeepsItsOwnDeliveries()
    {
        var resolver = Resolver(TestData.Definition(
            StateMachineId,
            projections: [ "SkillSummaryProjector" ],
            events: new Dictionary<string, StateMachineEventDefinition>
            {
                [EventName] = TestData.Event(),
                ["SkillDeletedV1"] = TestData.Event(hooks: [ "NotifySkillHook" ])
            }));

        var dispatches = await resolver.Resolve(
            [
                TestData.Row(TestData.ExecutionInfo(StateMachineId, EventName)),
                TestData.Row(TestData.ExecutionInfo(StateMachineId, "SkillDeletedV1"))
            ],
            CancellationToken.None);

        Assert.Single(dispatches[0].Deliveries);
        Assert.Equal(2, dispatches[1].Deliveries.Count);
    }

    private static async Task<List<HandlerDelivery>> Deliveries(
        SerializedPayloadMessage row, params StateMachineDefinition[] definitions) =>
        Assert.Single(await Resolver(definitions).Resolve([ row ], CancellationToken.None)).Deliveries;

    private static OutboxQueueResolver Resolver(params StateMachineDefinition[] definitions)
    {
        var provider = new TestDefinitionProvider(definitions);
        return new OutboxQueueResolver(
            provider,
            [ new StateMachineHookSource(provider, new ServiceCollection().BuildServiceProvider()) ]);
    }
}
