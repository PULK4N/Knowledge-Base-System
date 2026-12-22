using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Application.SessionKeys;
using IdentityModule.Domain;
using ProjectModule.Shared;
using ProjectModule.Application.DTOs;

namespace ProjectModule.Application.Commands;

public sealed class ProvisionSandboxCommand(
    StateMachineHandler handler, SandboxProjects projects, SessionKeyProtector protector
) : Command<SandboxProvisioningDto>
{
    public Guid ProjectId { get; set; }
    public Guid SandboxId { get; set; }
    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    protected override async Task<SandboxProvisioningDto> ExecuteInternal(Executor executor)
    {
        var session = new SandboxSession(new ProjectId(ProjectId), new SandboxId(SandboxId));
        var keys = new Dictionary<Guid, string>();
        var models = new Dictionary<Guid, AgentModelDto>();
        foreach (var user in await projects.Members(session))
        {
            var state = await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(user.Value));
            if (state?.StateData is not AccountStateData { IsCreated: true, IsAgent: true, IsDeleted: false } account)
                throw new InvalidOperationException("Every provisioned account must be an active agent.");
            keys.Add(user.Value, protector.Protect(user.Value, session));
            models.Add(user.Value, new AgentModelDto(account.Model, account.Reasoning));
        }

        return new SandboxProvisioningDto(protector.ProtectSupervisor(session), keys, models);
    }
}
