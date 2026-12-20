using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using SandboxModule.Domain.Events;
using SharedModule.Constants;

namespace SandboxModule.Application.Commands;

public sealed class RegisterSandboxAgentsCommand(StateMachineHandler handler, SandboxProjects projects) : Command<bool>
{
    public List<Guid> AgentIds { get; set; } = [];
    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { IsSandboxSupervisor: true, SandboxSession: not null });

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        var session = executor.SandboxSession!;
        var members = await projects.Members(session);
        var ready = AgentIds.Distinct().Select(id => new UserId(id)).ToList();
        if (ready.Any(id => !members.Contains(id)))
            throw new UnauthorizedAccessException("Unknown agent for this sandbox.");

        await handler.ExecuteEvents(EventPayload.Create(executor.Id, AggregateId.FromDatabaseGuid(session.SandboxId.Value),
            StateMachineIds.SandboxRuntime, new SandboxAgentsReadyV1([.. ready])));
        return true;
    }
}
