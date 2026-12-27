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
            return await Map(taskStateData, coordinator, 0);

        var agentNodes = new List<TaskTreeDto>();
        for (var stepIndex = 0; stepIndex < taskStateData.Steps.Count; stepIndex++)
            await AddStepAgents(taskStateData, stepIndex, agentNodes);

        var scripts = taskStateData.Steps
            .SelectMany((taskStep, index) => taskStep.ScriptIds
                .Select(scriptId => MapScript(taskStateData.Scripts[scriptId], index + 1)))
            .ToList();
        return new TaskTreeDto(rootId.Value, taskStateData.Name, "Sequence", 0, taskStateData.CurrentStepNumber,
            taskStateData.Status is TaskRunStatus.Completed or TaskRunStatus.Failed,
            taskStateData.Status == TaskRunStatus.Failed, null, null, [], agentNodes, scripts);
    }

    private async Task AddStepAgents(TaskStateData taskStateData, int stepIndex, List<TaskTreeDto> agentNodes)
    {
        var taskStep = taskStateData.Steps[stepIndex];
        foreach (var agentTaskId in taskStep.AgentIds)
        {
            agentNodes.Add(await Map(taskStateData, taskStateData.Agents[agentTaskId], stepIndex + 1));
        }
    }

    private static ScriptTaskDto MapScript(ScriptTask script, int stepNumber) =>
        new(script.Id.Value, stepNumber, script.RepositoryPath, script.Shell, script.Script, script.TimeoutMinutes,
            script.Status, script.ExitCode, script.Output, ScriptOutputFolder.Of(script));

    private async Task<TaskTreeDto> Map(TaskStateData taskStateData, AgentTask task, int stepNumber)
    {
        var children = new List<TaskTreeDto>();
        foreach (var childId in task.Children)
            children.Add(await Map(taskStateData, taskStateData.Agents[childId], 0));
        var attempt = task.CurrentAttempt;
        var session = attempt.ThreadId is { } threadId ? await reader.Session(threadId) : null;
        var agent = await reader.Agent(task.AgentId) is { } account
            ? string.IsNullOrWhiteSpace(account.DisplayName) ? account.UserName : account.DisplayName
            : "Deleted agent";
        return new TaskTreeDto(task.Id.Value, string.Empty, agent, stepNumber, 0, attempt.IsCompleted, false,
            attempt.Response, session?.Id.Value, task.Notes, children, []);
    }
}
