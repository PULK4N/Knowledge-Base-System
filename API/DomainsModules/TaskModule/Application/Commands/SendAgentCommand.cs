using ActionModule.Shared;
using ActionModule.Shared.Models;
using TaskModule.Application.DTOs;
using TaskModule.Domain.Events;
using TaskModule.Shared;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using SharedModule.Constants;

namespace TaskModule.Application.Commands;

/// <summary>Reopens a completed direct child in its own session with a follow-up message.</summary>
public sealed class SendAgentCommand(StateMachineHandler handler, CallerSessions callers, DelegationTargets targets)
    : Command<DelegationResult>
{
    public Guid SessionId { get; set; }
    public Guid TaskId { get; set; }
    public string Message { get; set; } = "";

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: false });

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(SessionId != Guid.Empty && TaskId != Guid.Empty && !string.IsNullOrWhiteSpace(Message));

    protected override async Task<DelegationResult> ExecuteInternal(Executor executor)
    {
        var caller = await callers.ResolveWithTask(executor, SessionId);
        var childId = new TaskId(TaskId);
        if (!caller.TaskStateData!.Agents.TryGetValue(childId, out var child) || child.ParentId != caller.Task!.Id)
            throw new UnauthorizedAccessException("Only a direct child of your task can receive a follow-up.");
        if (!(await targets.Of(caller.AgentId)).ContainsValue(child.AgentId))
            throw new UnauthorizedAccessException("You can no longer delegate to this agent.");

        await handler.ExecuteEvents(EventPayload.Create(executor.Id, caller.TaskStateData.Id, StateMachineIds.Tasks,
            new AgentTaskReopenedV1(childId, Message)));
        return new DelegationResult([TaskId]);
    }
}
