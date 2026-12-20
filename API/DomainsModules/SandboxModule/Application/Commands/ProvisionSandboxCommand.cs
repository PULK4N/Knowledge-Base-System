using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Application.SessionKeys;
using IdentityModule.Domain;
using ProjectModule.Shared;
using SandboxModule.Application.DTOs;
using SandboxModule.Domain.Events;
using SharedModule.Constants;

namespace SandboxModule.Application.Commands;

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
        foreach (var user in await projects.Members(session))
        {
            var state = await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(user.Value));
            if (state?.StateData is not AccountStateData { IsCreated: true, IsAgent: true, IsDeleted: false })
                throw new InvalidOperationException("Every provisioned account must be an active agent.");
            keys.Add(user.Value, protector.Protect(user.Value, session));
        }

        await handler.ExecuteEvents(EventPayload.Create(executor.Id, AggregateId.FromDatabaseGuid(SandboxId),
            StateMachineIds.SandboxRuntime, new SandboxProvisionedV1()));
        return new SandboxProvisioningDto(protector.ProtectSupervisor(session), keys);
    }
}
