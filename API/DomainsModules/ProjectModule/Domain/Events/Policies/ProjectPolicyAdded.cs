using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace ProjectModule.Domain.Events;

public interface IProjectPolicyAdded : IEvent;

public readonly record struct ProjectPolicyAddedV1(Policy Policy) : IProjectPolicyAdded
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var generalPoliciesStateData = (ProjectStateData)stateData;
        generalPoliciesStateData.Policies.Add(
            Policy.PolicyId,
            Policy with { UpdatedAt = eventExecutionInfo.Timestamp }
        );

        return generalPoliciesStateData;
    }
}

public readonly record struct ProjectPolicyAddedV2(
    Policy Policy,
    Guid SessionId,
    AggregateId MemoryAggregateId
) : IProjectPolicyAdded
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var generalPoliciesStateData = (ProjectStateData)stateData;
        generalPoliciesStateData.Policies.Add(
            Policy.PolicyId,
            Policy with { UpdatedAt = eventExecutionInfo.Timestamp }
        );

        generalPoliciesStateData.MemoryHistory.Add(
            new MemoryHistoryRecord(
                eventExecutionInfo.EventName,
                eventExecutionInfo.Timestamp,
                eventExecutionInfo.EventExecutor,
                MemoryAggregateId,
                Policy.PolicyId
            )
        );
        return generalPoliciesStateData;
    }
}
