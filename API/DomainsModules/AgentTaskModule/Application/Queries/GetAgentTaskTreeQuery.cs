using ActionModule.Shared;
using ActionModule.Shared.Models;
using AgentTaskModule.Application.DTOs;
using AgentTaskModule.Domain;
using AgentTaskModule.Shared;

namespace AgentTaskModule.Application.Queries;

/// <summary>
/// The whole assignment for the Sessions page, with agent names, session links and notes. Readable by whoever can
/// read sessions; a sandbox key is refused, because agents see only their own descendants through the MCP tools.
/// </summary>
public sealed class GetAgentTaskTreeQuery(AgentTaskReader reader) : Query<AgentTaskTreeDto>
{
    public Guid RootTaskId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.SandboxSession is null);

    public override Task<bool> CanExecute(Executor executor) => Task.FromResult(RootTaskId != Guid.Empty);

    protected override async Task<AgentTaskTreeDto> ExecuteInternal(Executor executor) =>
        await Map((await reader.Assignment(new AgentTaskId(RootTaskId))).Root);

    private async Task<AgentTaskTreeDto> Map(AgentTask task)
    {
        var children = new List<AgentTaskTreeDto>();
        foreach (var child in task.Children.Values)
            children.Add(await Map(child));
        var session = task.ThreadId is { } threadId ? await reader.Session(threadId) : null;
        var agent = await reader.Agent(task.AgentId) is { } account
            ? string.IsNullOrWhiteSpace(account.DisplayName) ? account.UserName : account.DisplayName
            : "Deleted agent";
        return new AgentTaskTreeDto(task.Id.Value, agent, task.IsCompleted, task.Response, session?.Id.Value,
            task.Notes, children);
    }
}
