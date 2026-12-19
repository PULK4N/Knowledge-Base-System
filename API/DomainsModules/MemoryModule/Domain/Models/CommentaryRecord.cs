namespace MemoryModule.Domain.Models;

/// <summary>
/// A progress note the agent wrote during a turn, before its final answer.
/// It is shown with the turn but kept out of search.
/// </summary>
public sealed class CommentaryRecord
{
    public string ItemId { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}
