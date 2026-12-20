using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using IdentityModule.Application.DTOs;

namespace IdentityModule.Application.Queries;

public sealed class GetAgentHierarchyQuery(StateMachineHandler handler) : Query<AgentHierarchyDto>
{
    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    protected override async Task<AgentHierarchyDto> ExecuteInternal(Executor executor) =>
        AgentHierarchyDto.FromStateData(await AgentCoordination.Read(handler));
}
