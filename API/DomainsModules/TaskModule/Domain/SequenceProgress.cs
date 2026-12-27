namespace TaskModule.Domain;

public static class SequenceProgress
{
    public static bool CurrentStepFinished(TaskStateData taskStateData) =>
        taskStateData.Status == TaskRunStatus.Running && taskStateData.CurrentStepNumber > 0 &&
        taskStateData.Steps[taskStateData.CurrentStepNumber - 1].AgentIds
            .All(id => taskStateData.Agents[id].CurrentAttempt.IsCompleted);

    public static bool IsInCurrentStep(TaskStateData taskStateData, AgentTask agent)
    {
        while (agent.ParentId is { } parentId)
            agent = taskStateData.Agents[parentId];

        return taskStateData.Status == TaskRunStatus.Running && taskStateData.CurrentStepNumber > 0 &&
            taskStateData.Steps[taskStateData.CurrentStepNumber - 1].AgentIds.Contains(agent.Id);
    }
}
