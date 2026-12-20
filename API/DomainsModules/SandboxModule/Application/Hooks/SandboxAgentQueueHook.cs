using System.Text.Json;
using EventSourcing.Core;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Application.HostActions;
using ProjectModule.Shared;
using SandboxModule.Domain;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;
using SharedModule.DistributedMessaging.Publishing;

namespace SandboxModule.Application.Hooks;

/// <summary>
/// Turns sandbox events into messages on the agent's queue. They go through the delivery outbox, so
/// they are sent in the same broker transaction that acknowledges the hook delivery. Host action
/// messages go only to sandbox agents, the ones a supervisor reads for; a completed request also
/// wakes whoever waits for it.
/// </summary>
public sealed class SandboxAgentQueueHook(
    IDeliveryOutbox outbox,
    StateMachineHandler stateMachineHandler,
    SandboxProjects projects,
    HostActionWaiters waiters
) : IEventHook
{
    public const string DefaultResultMessage =
        "Host action {actionName} ({actionId}) finished: {status}, exit code {exitCode}. "
        + "Output is in {outputDir}: {files}.";

    public async Task Execute(EventPayload payload, CancellationToken cancellationToken = default)
    {
        switch (payload.EventData)
        {
            case HostActionRequestedV2 { Request.AutoCompact: true } managed:
                SendManaged(managed.SandboxId, managed.Request.AgentId,
                    new AgentQueueMessage(AgentQueueMessage.CompactKind, managed.Request.SessionId,
                        null, payload.EventExecutionInfo.AggregateId.Value));
                break;
            case HostActionRequestedV1 { AutoCompact: true } requested:
                if (await IsSandboxAgent(requested.ProjectId, requested.AgentId))
                    Send(requested.AgentId.Value,
                        new AgentQueueMessage(AgentQueueMessage.CompactKind, requested.SessionId, null,
                            payload.EventExecutionInfo.AggregateId.Value));
                break;

            case HostActionCompletedV1:
                var request = (await stateMachineHandler.GetByAggregateId(payload.EventExecutionInfo.AggregateId))
                    ?.StateData as HostActionRequestStateData
                    ?? throw new InvalidOperationException(
                        $"Host action request '{payload.EventExecutionInfo.AggregateId}' does not exist.");
                var result = RenderResult(request);
                waiters.Complete(request.Id.Value, result);
                if (request.SandboxId is { } sandbox)
                    SendManaged(sandbox, request.AgentId,
                        new AgentQueueMessage(AgentQueueMessage.ResultKind, request.SessionId, result, request.Id.Value));
                else if (await IsSandboxAgent(request.ProjectId, request.AgentId))
                    Send(request.AgentId.Value,
                        new AgentQueueMessage(AgentQueueMessage.ResultKind, request.SessionId, result,
                            request.Id.Value));
                break;

            case SandboxMessageSentV1 sent:
                Send(sent.AgentId.Value,
                    new AgentQueueMessage(AgentQueueMessage.MessageKind, sent.ThreadId, sent.Text, null));
                break;
        }
    }

    public static string RenderResult(HostActionRequestStateData request) =>
        HostActionTemplate.Render(
            string.IsNullOrWhiteSpace(request.ResultMessage) ? DefaultResultMessage : request.ResultMessage,
            new Dictionary<string, string?>
            {
                ["actionName"] = request.ActionName,
                ["actionId"] = request.Id.Value.ToString("D"),
                ["outputDir"] = request.OutputDir,
                ["status"] = request.Outcome?.ToTemplateValue(),
                ["exitCode"] = request.ExitCode?.ToString(),
                ["files"] = request.Files.Count == 0 ? null : string.Join(", ", request.Files)
            });

    /// <summary>Agents on the host have no supervisor reading their queue, so they get no queue messages.</summary>
    private async Task<bool> IsSandboxAgent(ProjectId projectId, UserId agentId)
    {
        var project = await projects.Get(projectId.Value);
        return project?.SandboxConfiguration?.CoordinatorAgentId == agentId ||
            project?.Sandboxes.Values.Any(sandbox => sandbox.AgentId == agentId) == true;
    }

    private void SendManaged(SandboxId sandbox, UserId agent, AgentQueueMessage message) =>
        outbox.Send(AgentQueue.ForSandbox(sandbox.Value),
            JsonSerializer.Serialize(message with { AgentId = agent.Value }, AgentQueueJson.Options));

    private void Send(Guid agentId, AgentQueueMessage message) =>
        outbox.Send(AgentQueue.NameFor(agentId), JsonSerializer.Serialize(message, AgentQueueJson.Options));
}
