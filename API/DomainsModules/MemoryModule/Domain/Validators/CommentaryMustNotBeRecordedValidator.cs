using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using Shared.Interfaces;

namespace MemoryModule.Domain.Validators;

/// <summary>
/// Rejects a commentary whose Codex item ID the prompt already has, so a
/// resent queue record cannot show the same note twice.
/// </summary>
public sealed class CommentaryMustNotBeRecordedValidator : IPreEventValidator
{
    public EventValidationResult Validate(
        object stateData,
        EventPayload payload
    )
    {
        if (payload.EventData is not CodexCommentaryRecordedV1 eventData)
        {
            return EventValidationResult.FromPayload(
                payload,
                nameof(CommentaryMustNotBeRecordedValidator),
                false,
                $"{nameof(CommentaryMustNotBeRecordedValidator)} can only validate "
                    + $"{nameof(ICodexCommentaryRecorded)} events."
            );
        }

        var state = (MemoryStateData)stateData;
        var recorded =
            state.ChatPrompts.TryGetValue(eventData.PromptId, out var prompt)
            && prompt.Commentaries.Any(commentary => commentary.ItemId == eventData.ItemId);

        return EventValidationResult.FromPayload(
            payload,
            nameof(CommentaryMustNotBeRecordedValidator),
            !recorded,
            recorded
                ? $"The prompt with turn ID '{eventData.PromptId.Value}' already "
                    + $"has the commentary '{eventData.ItemId}'."
                : null
        );
    }
}
