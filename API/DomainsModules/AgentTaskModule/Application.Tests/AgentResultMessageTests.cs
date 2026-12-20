namespace AgentTaskModule.Application.Tests;

public sealed class AgentResultMessageTests
{
    private static readonly Guid Child = Guid.Parse("01a29b1b-0862-7329-af52-1d755881fd3f");
    private static readonly Guid Sibling = Guid.Parse("01a29b1b-0862-7329-af52-1d755881fd40");

    [Fact]
    public void Result_reads_as_text_and_names_its_task_on_the_first_line()
    {
        var prompt = new AgentResultMessage(Child, "test agent (QA)", "- `API`\n- `SPA`\n", 2,
            [new RemainingAgentTask(Sibling, "worker")]).ToPrompt();

        Assert.Equal(
            $"Agent result from test agent (QA) (task {Child}):\n\n- `API`\n- `SPA`\n\n" +
            "It left 2 note(s); read them with task_notes_read.\n" +
            $"Remaining tasks: worker (task {Sibling}).",
            prompt);
        Assert.Equal(Child, AgentResultMessage.ChildOf(prompt)!.Value.Value);
    }

    [Theory]
    [InlineData("Please build the API.")]
    [InlineData("Quote: Agent result from worker (task 01a29b1b-0862-7329-af52-1d755881fd3f):\n\nDone")]
    [InlineData("Agent result from worker (task not-a-task):\n\nDone")]
    public void Other_prompts_are_not_results(string prompt) => Assert.Null(AgentResultMessage.ChildOf(prompt));
}
