using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Application.DTOs;
using IdentityModule.Application.SessionKeys;
using IdentityModule.Domain;
using ProjectModule.Shared;

namespace ProjectModule.Application.Commands;

public sealed class GenerateSandboxSessionKeyCommand(
    SandboxProjects projects,
    StateMachineHandler handler,
    SessionKeyProtector protector
) : Command<SessionKeyDto>
{
    public Guid ProjectId { get; set; }
    public Guid SandboxId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(ProjectId != Guid.Empty && SandboxId != Guid.Empty);

    protected override async Task<SessionKeyDto> ExecuteInternal(Executor executor)
    {
        var session = new SandboxSession(new ProjectId(ProjectId), new SandboxId(SandboxId));
        var project = await projects.Get(ProjectId);
        if (project is null || !project.Sandboxes.TryGetValue(session.SandboxId, out var sandbox))
            throw new InvalidOperationException("The project has no such sandbox.");

        var agentId = (project.SandboxConfiguration?.CoordinatorAgentId ?? sandbox.AgentId).Value;
        var state = await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(agentId));
        if (state?.StateData is not AccountStateData { IsCreated: true, IsDeleted: false, IsAgent: true })
            throw new InvalidOperationException("The sandbox requires an active agent.");

        return new SessionKeyDto(protector.Protect(agentId, session));
    }
}
