using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using MemoryModule.Application.Models;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace MemoryModule.Application.Commands;

/// <summary>
/// Records a Codex commentary message, the progress note a sandbox agent
/// writes during a turn. Creates the session's memory when this is the first
/// record of the session. A commentary the prompt already has is skipped and
/// still succeeds, because the sender's queue resends a record whose answer
/// was lost and would otherwise retry it forever.
/// </summary>
public sealed class RecordCodexCommentaryCommand(
    StateMachineHandler stateMachineHandler
) : MemoryCommand
{
    public required ThreadId ThreadId { get; set; }
    public required PromptId PromptId { get; set; }
    public required string ItemId { get; set; }
    public required string Text { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(
            !string.IsNullOrWhiteSpace(ItemId)
            && !string.IsNullOrWhiteSpace(Text)
        );

    protected override async Task<MemoryCommandResult> ExecuteInternal(
        Executor executor
    )
    {
        var sessionMap = await stateMachineHandler.GetByAggregateId(
            AggregateId.FromDatabaseGuid(
                SharedModule.Constants.StateDataAggregateIds.SessionAggregateMap
            )
        );

        if (
            sessionMap?.StateData is SessionAggregateMapStateData map
            && map.AggregateIdsBySession.TryGetValue(ThreadId, out var memoryAggregateId)
        )
        {
            var memory = await stateMachineHandler.GetByAggregateId(memoryAggregateId);
            if (IsRecorded(memory?.StateData as MemoryStateData))
                return MemoryCommandResult.Ok;

            await stateMachineHandler.ExecuteEvents(
                CreatePayload(executor, memoryAggregateId)
            );

            return MemoryCommandResult.Ok;
        }

        var mapEvent = EventPayload.Create(
            executor.Id,
            MemoryAggregateIds.SessionAggregateMap,
            StateMachineIds.SessionAggregateMap,
            new SessionAggregateMapAddedV1(ThreadId, AggregateId.New())
        );

        await stateMachineHandler.ExecuteEvents(
            mapEvent,
            stateInfos =>
            {
                var state = (SessionAggregateMapStateData)stateInfos[0].StateData;

                var id = state.AggregateIdsBySession[ThreadId];
                return CodexMemoryCreation.WithSandbox(executor, id, [CreatePayload(executor, id)]);
            }
        );

        return MemoryCommandResult.Ok;
    }

    private bool IsRecorded(MemoryStateData? memory) =>
        memory is not null
        && memory.ChatPrompts.TryGetValue(PromptId, out var prompt)
        && prompt.Commentaries.Any(commentary => commentary.ItemId == ItemId);

    private EventPayload CreatePayload(Executor executor, AggregateId memoryAggregateId) =>
        EventPayload.Create(
            executor.Id,
            memoryAggregateId,
            StateMachineIds.Memory,
            new CodexCommentaryRecordedV1(ThreadId, PromptId, ItemId, Text)
        );
}
