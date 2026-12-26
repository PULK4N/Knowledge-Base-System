using TaskModule.Domain.Events;
using static TaskModule.Domain.Tests.AgentTaskAssignment;

namespace TaskModule.Domain.Tests;

public sealed class AgentTaskEventTests
{
    [Fact]
    public void Created_and_spawned_build_the_tree_under_the_root()
    {
        var taskStateData = Replay(Tree());

        var taskStep = Assert.Single(taskStateData.Steps);
        Assert.Equal(Root, Assert.Single(taskStep.AgentIds));
        Assert.Empty(taskStep.ScriptIds);
        Assert.Empty(taskStateData.Scripts);
        Assert.Equal(TaskRunStatus.Running, taskStateData.Status);
        Assert.All(taskStateData.Agents.Values, agent => Assert.Equal(Sandbox, agent.SandboxId));
        var root = taskStateData.Agents[Root];
        Assert.Equal((Root, Coordinator, (Guid?)RootThread), (root.Id, root.AgentId, root.CurrentAttempt.ThreadId));
        Assert.Equal(Developer, Assert.Single(root.Children));
        var developer = taskStateData.Agents[Developer];
        Assert.Equal((Root, DeveloperAgent), (developer.ParentId!.Value, developer.AgentId));
        Assert.Equal(Tester, Assert.Single(developer.Children));
        Assert.Equal(Developer, taskStateData.Agents[Tester].ParentId);
        Assert.Equal([Root, Developer, Tester], AgentTaskHierarchy.SelfAndDescendants(taskStateData, root).Select(task => task.Id));
    }

    [Fact]
    public void Bind_complete_handle_and_note_change_only_their_task()
    {
        var taskStateData = Replay([.. Tree(),
            new AgentTaskThreadBoundV1(Developer, DeveloperThread),
            new AgentTaskNoteAddedV1(Developer, "Found it."),
            new AgentTaskCompletedV1(Developer, "Done."),
            new AgentTaskResultHandledV1(Developer)]);

        var developer = taskStateData.Agents[Developer];
        var attempt = Assert.Single(developer.Attempts);
        Assert.Equal(DeveloperThread, attempt.ThreadId);
        Assert.Equal("Found it.", Assert.Single(developer.Notes).Content);
        Assert.Equal((true, true, "Done."), (attempt.IsCompleted, attempt.IsResultHandledByParent, attempt.Response));
        Assert.False(taskStateData.Agents[Root].CurrentAttempt.IsCompleted);
        Assert.Equal(TaskRunStatus.Running, taskStateData.Status);
    }

    [Fact]
    public void Reopened_clears_the_result_so_the_parent_waits_again()
    {
        var taskStateData = Replay([.. Tree(),
            new AgentTaskCompletedV1(Developer, "Done."),
            new AgentTaskResultHandledV1(Developer),
            new AgentTaskReopenedV1(Developer, "Fix the review findings.")]);

        var attempt = taskStateData.Agents[Developer].CurrentAttempt;
        Assert.Equal((false, false, (string?)null), (attempt.IsCompleted, attempt.IsResultHandledByParent, attempt.Response));
        Assert.True(AgentTaskHierarchy.HasUnfinishedChildren(taskStateData, taskStateData.Agents[Root]));
    }
}
