using System.Text.Json;
using SandboxModule.Domain;

namespace SandboxModule.Application.Tasks;

public sealed class AgentResultFormatter(SandboxTasks tasks)
{
    public async Task<string> Format(TaskStateData parent, Guid result)
    {
        var child = await tasks.Get(parent.Results[result]);
        var outcome = child.History.Single(item => item.ResultId == result);
        var remaining = new List<object>();
        foreach (var id in parent.Outstanding.Keys)
        {
            var pending = await tasks.Get(id);
            remaining.Add(new { taskId = id.Value, agent = (await tasks.Agent(pending.AgentId))?.UserName });
        }
        return JsonSerializer.Serialize(new
        {
            origin = "agent_result", taskId = child.Id.Value, agent = (await tasks.Agent(child.AgentId))?.UserName,
            status = outcome.Phase.ToString(), response = outcome.Response, noteCount = child.Notes.Count, remaining
        });
    }
}
