using IdentityModule.Domain;

namespace IdentityModule.Application.DTOs;

public sealed record AgentHierarchyDto(uint Revision, Dictionary<Guid, List<Guid>> AllowedDelegations)
{
    public static AgentHierarchyDto FromStateData(AgentCoordinationStateData graph) =>
        new(graph.Revision, graph.AllowedDelegations.ToDictionary(
            entry => entry.Key.Value, entry => entry.Value.Select(child => child.Value).Order().ToList()));
}
