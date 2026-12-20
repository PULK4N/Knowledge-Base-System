using System.Text.Json;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using AttachmentsModule.Application;
using EventSourcing.Core;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using MemoryModule.Application.Models;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace MemoryModule.Application.Commands;

public sealed class RecordClaudePromptHookCommand(
    StateMachineHandler stateMachineHandler,
    IAttachmentContentStorage attachmentContentStorage
) : MemoryCommand
{
    public required ThreadId ThreadId { get; set; }
    public required PromptId PromptId { get; set; }
    public required string HookEventName { get; set; }
    public required JsonElement Payload { get; set; }
    public List<MemoryAttachmentUpload> Attachments { get; set; } = [];

    /// <summary>
    /// Saves the attachment content first and then records the hook together
    /// with one attachment event per file. The two steps are not in one
    /// transaction: when the events fail, the saved content is left without an
    /// event that refers to it.
    /// </summary>
    protected override async Task<MemoryCommandResult> ExecuteInternal(
        Executor executor
    )
    {
        foreach (var upload in Attachments)
        {
            await attachmentContentStorage.Save(
                new AttachmentContentFile(
                    upload.Attachment.Id.Value,
                    upload.Attachment.Name,
                    upload.Attachment.FileType,
                    upload.Content
                )
            );
        }

        var project = await MemoryProjectAssignment.FromFolder(stateMachineHandler, executor, Payload);
        var sessionMap = await stateMachineHandler.GetByAggregateId(
            AggregateId.FromDatabaseGuid(
                SharedModule.Constants.StateDataAggregateIds.SessionAggregateMap
            )
        );

        if (sessionMap?.StateData is SessionAggregateMapStateData sessionAggregateMapStateData &&
                sessionAggregateMapStateData.AggregateIdsBySession.ContainsKey(ThreadId))
        {
            var aggregateId = sessionAggregateMapStateData.AggregateIdsBySession[ThreadId].Value;

            var payloads = CreateMemoryPayloads(executor, AggregateId.FromDatabaseGuid(aggregateId));
            await stateMachineHandler.ExecuteEvents(
                payloads[0],
                stateInfos => MemoryProjectAssignment.IfMissing(executor, stateInfos[0], project, payloads[1..])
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
                    CreateMemoryPayloads(executor, memoryAggregateId));
            }
        );

        return MemoryCommandResult.Ok;
    }

    private List<EventPayload> CreateMemoryPayloads(
        Executor executor,
        AggregateId memoryAggregateId
    ) =>
    [
        CreateMemoryPayload(
            executor,
            memoryAggregateId,
            new ClaudePromptHookRecordedV1(
                ThreadId,
                PromptId,
                HookEventName,
                Payload
            )
        ),
        .. Attachments.Select(
            upload => CreateMemoryPayload(
                executor,
                memoryAggregateId,
                new MemoryAttachmentAddedV1(PromptId, upload.Attachment)
            )
        )
    ];

    private static EventPayload CreateMemoryPayload(
        Executor executor,
        AggregateId memoryAggregateId,
        IEvent eventData
    ) =>
        EventPayload.Create(
            executor.Id,
            memoryAggregateId,
            StateMachineIds.Memory,
            eventData
        );
}
