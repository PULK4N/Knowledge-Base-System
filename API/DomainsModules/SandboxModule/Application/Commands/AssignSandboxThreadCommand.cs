using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using SandboxModule.Domain.Events;
using SharedModule.Constants;

namespace SandboxModule.Application.Commands;

public sealed class AssignSandboxThreadCommand(StateMachineHandler handler, SandboxProjects projects) : Command<bool>
{
    public Guid AgentId { get; set; }
    public Guid ThreadId { get; set; }
    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { IsSandboxSupervisor: true, SandboxSession: not null });

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        var session = executor.SandboxSession!;
        var runtime = await projects.Runtime(session.SandboxId);
        if (runtime is null)
            throw new UnauthorizedAccessException();
        if (runtime.ThreadOwners.TryGetValue(ThreadId, out var existing) && existing.Value == AgentId)
            return true;
        await handler.ExecuteEvents(EventPayload.Create(executor.Id, AggregateId.FromDatabaseGuid(session.SandboxId.Value),
            StateMachineIds.SandboxRuntime, new SandboxThreadAssignedV1(ThreadId, new UserId(AgentId))));
        return true;
    }
}
