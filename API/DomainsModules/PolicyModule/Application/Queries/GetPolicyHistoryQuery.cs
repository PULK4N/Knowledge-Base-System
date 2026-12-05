using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using PolicyModule.Application.DTOs;
using PolicyModule.Domain;
using PolicyModule.Domain.Models;
using SharedModule.Constants;

namespace PolicyModule.Application.Queries;

public enum PolicyScope
{
    General,
    Topic,
    AgentFamily
}

/// <summary>
/// Returns one active policy with the changes recorded for it. History is kept
/// per aggregate, so the records of the owning aggregate are filtered by policy.
/// </summary>
public sealed class GetPolicyHistoryQuery(
    StateCalculator stateCalculator,
    IEventStore eventStore,
    IAccountNameReader accountNameReader
) : PolicyQuery<PolicyHistoryDto?>(stateCalculator, eventStore)
{
    public required PolicyScope Scope { get; set; }

    /// <summary>Topic or agent family name; unused for general policies.</summary>
    public string? ScopeName { get; set; }

    public required Guid PolicyId { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(
            PolicyId != Guid.Empty
            && Scope switch
            {
                PolicyScope.Topic or PolicyScope.AgentFamily =>
                    !string.IsNullOrWhiteSpace(ScopeName),
                _ => true
            }
        );

    protected override async Task<PolicyHistoryDto?> ExecuteInternal(
        Executor executor
    )
    {
        var policyId = PolicyModule.Shared.PolicyId.FromDatabaseGuid(PolicyId);
        var generalId = AggregateId.FromDatabaseGuid(
            StateDataAggregateIds.GeneralPolicies
        );
        var general = await Replay<GeneralPoliciesStateData>(
            await GetEvents([generalId]),
            generalId
        );
        if (general is null)
            return null;

        var policies = Scope switch
        {
            PolicyScope.Topic => general.Topics.GetValueOrDefault(
                new TopicName(ScopeName!)
            )?.Policies,
            PolicyScope.AgentFamily => general.AgentFamilies.GetValueOrDefault(
                AgentFamilyName.Normalized(ScopeName!)
            )?.Policies,
            _ => general.Policies
        };

        if (policies is null || !policies.TryGetValue(policyId, out var policy))
            return null;

        var history = general.MemoryHistory
            .Where(record => record.PolicyId == policy.PolicyId)
            .ToList();
        var executorNames = await accountNameReader.GetNames(
            history.Select(record => record.Executor.Value).Distinct().ToList()
        );

        return PolicyHistoryDto.FromModel(policy, history, executorNames);
    }
}
