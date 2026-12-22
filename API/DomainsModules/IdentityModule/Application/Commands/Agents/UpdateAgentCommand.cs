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
/// Saves an agent's names, permissions and model in one write. The rename and model events are added
/// only when those values changed, so saving permissions alone leaves no rename in the history.
/// </summary>
public sealed class UpdateAgentCommand(StateMachineHandler handler) : Command<AgentDto>
{
    public Guid AgentId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public bool IsAdministrator { get; set; }
    public List<string> Permissions { get; set; } = [];
    public string? Model { get; set; }
    public string? Reasoning { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    protected override async Task<AgentDto> ExecuteInternal(Executor executor)
    {
        var agentId = AggregateId.FromDatabaseGuid(AgentId);
        var userName = UserName.Trim();
        var displayName = string.IsNullOrWhiteSpace(DisplayName) ? userName : DisplayName.Trim();
        var permissionsSet = EventPayload.Create(executor.Id, agentId, StateMachineIds.Identity,
            new AgentPermissionsSetV1(IsAdministrator, [..Permissions.Distinct()]));

        var model = Model?.Trim() ?? string.Empty;
        var reasoning = Reasoning?.Trim() ?? string.Empty;

        var stateInfos = await handler.ExecuteEvents(permissionsSet, states =>
        {
            var account = (AccountStateData)states.Single(state => state.AggregateId == agentId).StateData;
            var payloads = new List<EventPayload>();
            if (account.UserName != userName || account.DisplayName != displayName)
                payloads.Add(EventPayload.Create(executor.Id, agentId, StateMachineIds.Identity,
                    new AgentRenamedV1(userName, displayName)));
            if (account.Model != model || account.Reasoning != reasoning)
                payloads.Add(EventPayload.Create(executor.Id, agentId, StateMachineIds.Identity,
                    new AgentModelSetV1(model, reasoning)));
            return payloads;
        });

        return AgentDto.FromStateData((AccountStateData)stateInfos[agentId].StateData);
    }
}
