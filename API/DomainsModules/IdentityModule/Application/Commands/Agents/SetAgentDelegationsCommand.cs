using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Application.DTOs;
using IdentityModule.Domain;
using IdentityModule.Domain.Events;
using IdentityModule.Shared;
using SharedModule.Constants;

namespace IdentityModule.Application.Commands;

public sealed class SetAgentDelegationsCommand(StateMachineHandler handler) : Command<AgentHierarchyDto>
{
    public Guid AgentId { get; set; }
    public List<Guid> Children { get; set; } = [];
    public uint ExpectedRevision { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    public override async Task<bool> CanExecute(Executor executor)
    {
        foreach (var id in Children.Prepend(AgentId).Distinct())
        {
            if (id == Guid.Empty)
                return false;
            var state = await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(id));
            if (state?.StateData is not AccountStateData { IsCreated: true, IsAgent: true, IsDeleted: false })
                return false;
        }
        return true;
    }

    protected override async Task<AgentHierarchyDto> ExecuteInternal(Executor executor)
    {
        var change = new AgentDelegationsSetV1(new UserId(AgentId),
            [.. Children.Select(id => new UserId(id))], ExpectedRevision);
        var state = await handler.ExecuteEvents(EventPayload.Create(executor.Id, AgentCoordination.Id,
            StateMachineIds.AgentCoordination, change));
        return AgentHierarchyDto.FromStateData((AgentCoordinationStateData)state.StateData);
    }
}
