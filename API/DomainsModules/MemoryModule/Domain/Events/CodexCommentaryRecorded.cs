using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using MemoryModule.Domain.Models;

namespace MemoryModule.Domain.Events;

public interface ICodexCommentaryRecorded : IEvent;

/// <summary>
/// A Codex commentary message: a progress note written during a turn.
/// <see cref="ItemId"/> is the Codex item ID, unique within the turn.
/// </summary>
public sealed record CodexCommentaryRecordedV1(
    ThreadId ThreadId,
    PromptId PromptId,
    string ItemId,
    string Text
) : ICodexCommentaryRecorded
{
    public object Apply(
        object stateData,
        EventExecutionInfo eventExecutionInfo
    )
    {
        var state = (MemoryStateData)stateData;

        if (state.ChatPrompts.Count == 0)
            state.ThreadId = ThreadId;

        var commentary = new CommentaryRecord
        {
            ItemId = ItemId,
            Text = Text,
            Timestamp = eventExecutionInfo.Timestamp
        };

        if (state.ChatPrompts.TryGetValue(PromptId, out var chatPrompt))
        {
            chatPrompt.Commentaries.Add(commentary);
            return state;
        }

        state.ChatPrompts.Add(
            PromptId,
            new ChatPrompt
            {
                PromptId = PromptId,
                PromptStartTimestamp = eventExecutionInfo.Timestamp,
                Commentaries = [commentary]
            }
        );

        return state;
    }
}
