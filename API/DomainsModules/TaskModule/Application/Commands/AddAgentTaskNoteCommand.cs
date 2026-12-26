using ActionModule.Shared;
using ActionModule.Shared.Models;
using TaskModule.Domain.Events;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using SharedModule.Constants;

namespace TaskModule.Application.Commands;

public sealed class AddAgentTaskNoteCommand(StateMachineHandler handler, CallerSessions callers) : Command<bool>
{
    public Guid SessionId { get; set; }
    public string Content { get; set; } = "";

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: false });

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(SessionId != Guid.Empty && !string.IsNullOrWhiteSpace(Content));

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        var caller = await callers.ResolveWithTask(executor, SessionId);
        await handler.ExecuteEvents(EventPayload.Create(executor.Id, caller.TaskStateData!.Id, StateMachineIds.Tasks,
            new AgentTaskNoteAddedV1(caller.Task!.Id, Content)));
        return true;
    }
}
