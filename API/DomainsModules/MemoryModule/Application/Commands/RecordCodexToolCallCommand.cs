using System.Text.Json;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using MemoryModule.Application.Models;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace MemoryModule.Application.Commands;

public sealed class RecordCodexToolCallCommand(
    StateMachineHandler stateMachineHandler
) : MemoryCommand
{
    public required ThreadId ThreadId { get; set; }
    public required PromptId PromptId { get; set; }
    public required string ToolName { get; set; }
    public required string ToolUseId { get; set; }
    public required JsonElement Payload { get; set; }

    protected override async Task<MemoryCommandResult> ExecuteInternal(
        Executor executor
    )
    {
        var project = await MemoryProjectAssignment.FromFolder(stateMachineHandler, executor, Payload);
        var sessionMap = await stateMachineHandler.GetByAggregateId(
            AggregateId.FromDatabaseGuid(
                SharedModule.Constants.StateDataAggregateIds.SessionAggregateMap
            )
        );

        if (
            sessionMap?.StateData
                is SessionAggregateMapStateData sessionAggregateMapStateData
            && sessionAggregateMapStateData.AggregateIdsBySession.ContainsKey(
                ThreadId
            )
        )
        {
            var aggregateId = sessionAggregateMapStateData.AggregateIdsBySession[
                ThreadId
            ].Value;

            var payload = EventPayload.Create(
                executor.Id,
                AggregateId.FromDatabaseGuid(aggregateId),
                StateMachineIds.Memory,
                new CodexToolCallRecordedV1(
                    ThreadId,
                    PromptId,
                    ToolName,
                    ToolUseId,
                    Payload
                )
            );

            await stateMachineHandler.ExecuteEvents(
                payload,
                stateInfos => MemoryProjectAssignment.IfMissing(executor, stateInfos[0], project, [])
            );

            return MemoryCommandResult.Ok;
        }

        var mapEvent = EventPayload.Create(
            executor.Id,
            MemoryAggregateIds.SessionAggregateMap,
            StateMachineIds.SessionAggregateMap,
            new SessionAggregateMapAddedV1(
                ThreadId,
                AggregateId.New()
            )
        );

        await stateMachineHandler.ExecuteEvents(
            mapEvent,
            stateInfos =>
            {
                var state = (SessionAggregateMapStateData)stateInfos[0].StateData;
                var memoryAggregateId = state.AggregateIdsBySession[ThreadId];

                return MemoryProjectAssignment.OnCreation(executor, memoryAggregateId, project,
                    CodexMemoryCreation.WithSandbox(executor, memoryAggregateId,
                [
                    EventPayload.Create(
                        executor.Id,
                        memoryAggregateId,
                        StateMachineIds.Memory,
                        new CodexToolCallRecordedV1(
                            ThreadId,
                            PromptId,
                            ToolName,
                            ToolUseId,
                            Payload
                        )
                    )
                ]));
            }
        );

        return MemoryCommandResult.Ok;
    }
}
