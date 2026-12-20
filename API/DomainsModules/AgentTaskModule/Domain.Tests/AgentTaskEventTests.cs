using AgentTaskModule.Domain.Events;
using static AgentTaskModule.Domain.Tests.AgentTaskAssignment;

namespace AgentTaskModule.Domain.Tests;

public sealed class AgentTaskEventTests
{
    [Fact]
    public void Created_and_spawned_build_the_tree_under_the_root()
    {
        var state = Replay(Tree());

        Assert.Equal(Sandbox, state.SandboxId);
        Assert.Equal((Root, Coordinator, (Guid?)RootThread), (state.Root.Id, state.Root.AgentId, state.Root.ThreadId));
        var developer = state.Root.Children[Developer];
        Assert.Equal((Root, DeveloperAgent), (developer.ParentId!.Value, developer.AgentId));
        Assert.Equal(Developer, developer.Children[Tester].ParentId);
        Assert.Equal([Root, Developer, Tester], state.Root.SelfAndDescendants().Select(task => task.Id));
    }

    [Fact]
    public void Bind_complete_handle_and_note_change_only_their_task()
    {
        var state = Replay([.. Tree(),
            new AgentTaskThreadBoundV1(Developer, DeveloperThread),
            new AgentTaskNoteAddedV1(Developer, "Found it."),
            new AgentTaskCompletedV1(Developer, "Done."),
            new AgentTaskResultHandledV1(Developer)]);

        var developer = state.Find(Developer)!;
        Assert.Equal(DeveloperThread, developer.ThreadId);
        Assert.Equal("Found it.", Assert.Single(developer.Notes).Content);
        Assert.Equal((true, true, "Done."), (developer.IsCompleted, developer.IsResultHandledByParent, developer.Response));
        Assert.False(state.Root.IsCompleted);
    }

    [Fact]
    public void Reopened_clears_the_result_so_the_parent_waits_again()
    {
        var state = Replay([.. Tree(),
            new AgentTaskCompletedV1(Developer, "Done."),
            new AgentTaskResultHandledV1(Developer),
            new AgentTaskReopenedV1(Developer, "Fix the review findings.")]);

        var developer = state.Find(Developer)!;
        Assert.Equal((false, false, (string?)null), (developer.IsCompleted, developer.IsResultHandledByParent, developer.Response));
        Assert.True(state.Root.HasUnfinishedChildren);
    }
}
