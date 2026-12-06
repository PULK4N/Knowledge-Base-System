using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Application.DTOs;
using IdentityModule.Domain;
using IdentityModule.Domain.Events;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace IdentityModule.Application.Commands;

/// <summary>
/// Saves an agent's names and permissions in one write. The rename event is added only when the
/// username or display name changed, so saving permissions alone leaves no rename in the history.
/// </summary>
public sealed class UpdateAgentCommand(StateMachineHandler handler) : Command<AgentDto>
{
    public Guid AgentId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public bool IsAdministrator { get; set; }
    public List<string> Permissions { get; set; } = [];

    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    protected override async Task<AgentDto> ExecuteInternal(Executor executor)
    {
        var agentId = AggregateId.FromDatabaseGuid(AgentId);
        var userName = UserName.Trim();
        var displayName = string.IsNullOrWhiteSpace(DisplayName) ? userName : DisplayName.Trim();
        var permissionsSet = EventPayload.Create(executor.Id, agentId, StateMachineIds.Identity,
            new AgentPermissionsSetV1(IsAdministrator, [..Permissions.Distinct()]));

        var stateInfos = await handler.ExecuteEvents(permissionsSet, states =>
        {
            var account = (AccountStateData)states.Single(state => state.AggregateId == agentId).StateData;
            return account.UserName == userName && account.DisplayName == displayName
                ? []
                : [EventPayload.Create(executor.Id, agentId, StateMachineIds.Identity,
                    new AgentRenamedV1(userName, displayName))];
        });

        return AgentDto.FromStateData((AccountStateData)stateInfos[agentId].StateData);
    }
}
