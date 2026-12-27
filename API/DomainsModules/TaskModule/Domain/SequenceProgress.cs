namespace TaskModule.Domain;

public static class SequenceProgress
{
    /// <summary>Everything in the step has ended, whether or not its scripts succeeded.</summary>
    public static bool CurrentStepFinished(TaskStateData taskStateData) =>
        IsStepRunning(taskStateData) &&
        CurrentStep(taskStateData).AgentIds.All(id => taskStateData.Agents[id].CurrentAttempt.IsCompleted) &&
        CurrentStep(taskStateData).ScriptIds.All(id => HasEnded(taskStateData.Scripts[id]));

    public static bool CurrentStepSucceeded(TaskStateData taskStateData) =>
        CurrentStepFinished(taskStateData) &&
        CurrentStep(taskStateData).ScriptIds
            .All(id => taskStateData.Scripts[id].Status == ScriptTaskStatus.Succeeded);

    public static bool IsInCurrentStep(TaskStateData taskStateData, AgentTask agent)
    {
        while (agent.ParentId is { } parentId)
            agent = taskStateData.Agents[parentId];

        return IsStepRunning(taskStateData) && CurrentStep(taskStateData).AgentIds.Contains(agent.Id);
    }

    public static bool IsInCurrentStep(TaskStateData taskStateData, ScriptTask script) =>
        IsStepRunning(taskStateData) && CurrentStep(taskStateData).ScriptIds.Contains(script.Id);

    public static bool HasEnded(ScriptTask script) =>
        script.Status is not (ScriptTaskStatus.Waiting or ScriptTaskStatus.Running);

    /// <summary>Chats have no steps, and a sequence that has not started or has ended has none running.</summary>
    private static bool IsStepRunning(TaskStateData taskStateData) =>
        taskStateData.Status == TaskRunStatus.Running && taskStateData.CurrentStepNumber > 0;

    private static TaskStep CurrentStep(TaskStateData taskStateData) =>
        taskStateData.Steps[taskStateData.CurrentStepNumber - 1];
}
