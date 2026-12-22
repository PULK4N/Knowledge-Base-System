using EventSourcing.Shared.Models;
using IdentityModule.Shared;

namespace IdentityModule.Domain;

public sealed class AgentCoordinationStateData(AggregateId id) : ISharedStateData
{
    public AggregateId Id { get; init; } = id;
    public bool IsDeleted { get; set; }
    public uint Revision { get; set; }
    public Dictionary<UserId, HashSet<UserId>> AllowedDelegations { get; } = [];

    /// <summary>Includes the starting agent so a coordinator can work alone.</summary>
    public HashSet<UserId> ReachableFrom(UserId start)
    {
        var visited = new HashSet<UserId>();
        var pending = new Stack<UserId>();
        pending.Push(start);
        while (pending.TryPop(out var agent))
        {
            if (!visited.Add(agent) || !AllowedDelegations.TryGetValue(agent, out var children))
                continue;
            foreach (var child in children)
                pending.Push(child);
        }
        return visited;
    }
}
