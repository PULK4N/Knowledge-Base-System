using ProjectModule.Application;
using System.Text.Json;
using IdentityModule.Shared;
using ProjectModule.Shared;
using SandboxModule.Shared;
using SharedModule.DistributedMessaging.Publishing;

namespace SandboxModule.Application;

/// <summary>
/// Sends host action messages to the thread that requested the action. Only sandbox agents get them, because
/// only they have a supervisor reading their queue.
/// </summary>
public sealed class AgentQueueSender(IQueuePublisher publisher, SandboxProjects projects)
{
    public async Task Send(ProjectId projectId, SandboxId? sandboxId, UserId agentId, AgentQueueMessage message)
    {
        if (sandboxId is { } sandbox)
            await Publish(AgentQueue.ForSandbox(sandbox.Value), message with { AgentId = agentId.Value });
        else if (await IsSandboxAgent(projectId, agentId))
            await Publish(AgentQueue.NameFor(agentId.Value), message);
    }

    private async Task<bool> IsSandboxAgent(ProjectId projectId, UserId agentId)
    {
        var project = await projects.Get(projectId.Value);
        return project?.SandboxConfiguration?.CoordinatorAgentId == agentId ||
            project?.Sandboxes.Values.Any(sandbox => sandbox.AgentId == agentId) == true;
    }

    private Task Publish(string queue, AgentQueueMessage message) =>
        publisher.Send(queue, JsonSerializer.Serialize(message, AgentQueueJson.Options), CancellationToken.None);
}
