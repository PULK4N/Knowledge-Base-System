using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Application.DTOs;
using IdentityModule.Domain;
using IdentityModule.Domain.Events;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace IdentityModule.Application.Commands;

public sealed class CreateAgentCommand(StateMachineHandler handler) : Command<AgentDto>
{
    public string UserName { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public bool IsAdministrator { get; set; }
    public List<string> Permissions { get; set; } = [];
    public string? Model { get; set; }
    public string? Reasoning { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    protected override async Task<AgentDto> ExecuteInternal(Executor executor)
    {
        var agentId = AggregateId.New();
        var userName = UserName.Trim();
        var displayName = string.IsNullOrWhiteSpace(DisplayName) ? userName : DisplayName.Trim();
        var model = Model?.Trim() ?? string.Empty;
        var reasoning = Reasoning?.Trim() ?? string.Empty;
        var created = EventPayload.Create(executor.Id, agentId, StateMachineIds.Identity,
            new AgentCreatedV1(userName, displayName, IsAdministrator, [..Permissions.Distinct()]));

        var stateInfos = await handler.ExecuteEvents(created, _ => model.Length == 0 && reasoning.Length == 0
            ? []
            : [EventPayload.Create(executor.Id, agentId, StateMachineIds.Identity,
                new AgentModelSetV1(model, reasoning))]);

        return AgentDto.FromStateData((AccountStateData)stateInfos[agentId].StateData);
    }
}
