using ActionModule.Shared;
using ActionModule.Shared.Models;
using AdministrationModule.Application.DTOs;
using AdministrationModule.Application.Persistence;
using EventSourcing.Core.Interfaces;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Models;
using SharedModule.DistributedMessaging.Projections;

namespace AdministrationModule.Application.Commands;

public sealed class QueueProjectionReplayCommand(
    IStateMachineDefinitionProvider definitionProvider,
    IProjectionReplayRepository replayRepository,
    IOutbox outbox,
    IProjectionCheckpointCache checkpoints
) : Command<ProjectionReplayQueuedResult>
{
    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    public required string StateMachineId { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(
            !string.IsNullOrWhiteSpace(StateMachineId)
            && definitionProvider
                .GetAll()
                .Any(
                    definition =>
                        definition.Id == StateMachineId
                        && (
                            definition.Projections.Count > 0
                            || definition.Events.Values.Any(
                                eventDefinition =>
                                    eventDefinition.Projections.Count > 0
                            )
                        )
                )
        );

    protected override async Task<ProjectionReplayQueuedResult>
        ExecuteInternal(Executor executor)
    {
        var lastEvents = await replayRepository.GetLastEvents(
            StateMachineId
        );
        var projectorNames = ProjectorNames();
        var stateInfos = lastEvents.ToDictionary(
            payload => payload.EventExecutionInfo.AggregateId,
            payload => CreateStateInfo(payload, projectorNames)
        );

        if (stateInfos.Count > 0)
        {
            await checkpoints.Invalidate(StateMachineId);
            await outbox.Write(stateInfos);
        }

        return ProjectionReplayQueuedResult.Queued(
            stateInfos.Count
        );
    }

    private List<string> ProjectorNames()
    {
        var definition = definitionProvider.Get(StateMachineId);
        return definition.Projections
            .Concat(definition.Events.Values.SelectMany(eventDefinition => eventDefinition.Projections))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Asks for the projectors instead of sending the aggregate's last event again, because that
    /// event would also start its hooks a second time.
    /// </summary>
    private static StateInfo CreateStateInfo(EventPayload payload, List<string> projectorNames)
    {
        var executionInfo = payload.EventExecutionInfo;
        var stateInfo = StateInfo.Create(
            new object(),
            executionInfo.StateMachineId,
            executionInfo.AggregateId
        );
        stateInfo.CurrentOrderNumber = executionInfo.OrderNumber;
        stateInfo.LastUpdateTimestamp = executionInfo.Timestamp;
        stateInfo.LastExecutedPayloads =
        [
            EventPayload.Create(
                executionInfo.EventExecutor,
                executionInfo.AggregateId,
                executionInfo.StateMachineId,
                new ProjectionRefreshRequested(projectorNames)
            )
        ];

        return stateInfo;
    }
}
