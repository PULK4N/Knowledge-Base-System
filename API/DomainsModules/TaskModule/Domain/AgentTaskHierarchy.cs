namespace TaskModule.Domain;

public static class AgentTaskHierarchy
{
    public static bool HasUnfinishedChildren(TaskStateData taskStateData, AgentTask parent) =>
        parent.Children.Any(id => taskStateData.Agents[id].CurrentAttempt is not
            { IsCompleted: true, IsResultHandledByParent: true });

    /// <summary>Visits the requested subtree in delegation order, with each parent before its children.</summary>
    public static IEnumerable<AgentTask> SelfAndDescendants(TaskStateData taskStateData, AgentTask task) =>
        task.Children.SelectMany(id => SelfAndDescendants(taskStateData, taskStateData.Agents[id])).Prepend(task);
}
