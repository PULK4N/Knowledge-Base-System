using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Domain;
using SharedModule.Constants;

namespace IdentityModule.Application;

public static class AgentCoordination
{
    public static AggregateId Id => AggregateId.FromDatabaseGuid(StateDataAggregateIds.AgentCoordination);

    public static async Task<AgentCoordinationStateData> Read(StateMachineHandler handler) =>
        (AgentCoordinationStateData?) (await handler.GetByAggregateId(Id))?.StateData
        ?? new AgentCoordinationStateData(Id);
}
