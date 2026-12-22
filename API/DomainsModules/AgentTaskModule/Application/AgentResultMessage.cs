using System.Text;
using System.Text.RegularExpressions;
using AgentTaskModule.Shared;

namespace AgentTaskModule.Application;

/// <summary>
/// The prompt a parent session receives when a child finishes: readable text whose first line names the child's
/// task, so the session hook can read it back and mark the child's result as handled.
/// </summary>
public sealed partial record AgentResultMessage(
    Guid TaskId,
    string Agent,
    string Response,
    int NoteCount,
    List<RemainingAgentTask> Remaining
)
{
    public string ToPrompt()
    {
        var prompt = new StringBuilder()
            .Append($"Agent result from {Agent} (task {TaskId}):\n\n")
            .Append(Response.Trim())
            .Append("\n\n");
        if (NoteCount > 0)
            prompt.Append($"It left {NoteCount} note(s); read them with task_notes_read.\n");
        prompt.Append(Remaining.Count == 0
            ? "Remaining tasks: none."
            : $"Remaining tasks: {string.Join(", ", Remaining.Select(task => $"{task.Agent} (task {task.TaskId})"))}.");
        return prompt.ToString();
    }

    /// <summary>The finished child's task, when the prompt is an agent result.</summary>
    public static AgentTaskId? ChildOf(string prompt) =>
        FirstLine().Match(prompt) is { Success: true } match ? new AgentTaskId(Guid.Parse(match.Groups[1].Value)) : null;

    [GeneratedRegex(@"\AAgent result from [^\r\n]* \(task ([0-9a-fA-F-]{36})\):\r?\n")]
    private static partial Regex FirstLine();
}

public sealed record RemainingAgentTask(Guid TaskId, string Agent);
