using ActionModule.Shared;
using ActionModule.Shared.Models;
using TaskModule.Application.DTOs;
using TaskModule.Domain;
using TaskModule.Shared;

namespace TaskModule.Application.Queries;

/// <summary>
/// The whole assignment for the Sessions page, with agent names, session links and notes. Readable by whoever can
/// read sessions; a sandbox key is refused, because agents see only their own descendants through the MCP tools.
/// </summary>
public sealed class GetTaskTreeQuery(TaskReader reader) : Query<TaskTreeDto>
{
    public Guid RootTaskId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.SandboxSession is null);

    public override Task<bool> CanExecute(Executor executor) => Task.FromResult(RootTaskId != Guid.Empty);

    protected override async Task<TaskTreeDto> ExecuteInternal(Executor executor)
    {
        var rootId = new TaskId(RootTaskId);
        var taskStateData = await reader.GetTaskStateData(rootId);
        if (taskStateData.Agents.TryGetValue(rootId, out var coordinator))
            return await Map(taskStateData, coordinator);

        var agentNodes = new List<TaskTreeDto>();
        for (var stepIndex = 0; stepIndex < taskStateData.Steps.Count; stepIndex++)
            await AddStepAgents(taskStateData, stepIndex, agentNodes);

        return new TaskTreeDto(rootId.Value, "Sequence", taskStateData.Status == TaskRunStatus.Completed,
            null, null, [], agentNodes) { Name = taskStateData.Name, CurrentStepNumber = taskStateData.CurrentStepNumber };
    }

    private async Task AddStepAgents(TaskStateData taskStateData, int stepIndex, List<TaskTreeDto> agentNodes)
    {
        var taskStep = taskStateData.Steps[stepIndex];
        foreach (var agentTaskId in taskStep.AgentIds)
        {
            var agentNode = await Map(taskStateData, taskStateData.Agents[agentTaskId]);
            agentNodes.Add(agentNode with { StepNumber = stepIndex + 1 });
        }
    }

    private async Task<TaskTreeDto> Map(TaskStateData taskStateData, AgentTask task)
    {
        var children = new List<TaskTreeDto>();
        foreach (var childId in task.Children)
            children.Add(await Map(taskStateData, taskStateData.Agents[childId]));
        var attempt = task.CurrentAttempt;
        var session = attempt.ThreadId is { } threadId ? await reader.Session(threadId) : null;
        var agent = await reader.Agent(task.AgentId) is { } account
            ? string.IsNullOrWhiteSpace(account.DisplayName) ? account.UserName : account.DisplayName
            : "Deleted agent";
        return new TaskTreeDto(task.Id.Value, agent, attempt.IsCompleted, attempt.Response, session?.Id.Value,
            task.Notes, children);
    }
}
