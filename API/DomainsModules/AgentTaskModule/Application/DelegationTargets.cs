using EventSourcing.Core;
using IdentityModule.Application;
using IdentityModule.Shared;

namespace AgentTaskModule.Application;

/// <summary>The agents a caller may delegate to directly, by username.</summary>
public sealed class DelegationTargets(StateMachineHandler handler, AgentTaskReader reader)
{
    public async Task<Dictionary<string, UserId>> Of(UserId callerId)
    {
        var graph = await AgentCoordination.Read(handler);
        var targets = new Dictionary<string, UserId>(StringComparer.OrdinalIgnoreCase);
        if (!graph.AllowedDelegations.TryGetValue(callerId, out var children))
            return targets;
        foreach (var childId in children)
            if (await reader.Agent(childId) is { } account)
                targets[account.UserName] = childId;
        return targets;
    }
}
