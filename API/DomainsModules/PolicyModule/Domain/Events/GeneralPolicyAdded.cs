using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using PolicyModule.Domain.Models;

namespace PolicyModule.Domain.Events;

public interface IGeneralPolicyAdded : IEvent;

public readonly record struct GeneralPolicyAddedV1(Policy Policy) : IGeneralPolicyAdded
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var generalPoliciesStateData = (GeneralPoliciesStateData)stateData;
        generalPoliciesStateData.Policies.Add(
            Policy.PolicyId,
            Policy with { UpdatedAt = eventExecutionInfo.Timestamp }
        );

        return generalPoliciesStateData;
    }
}

public readonly record struct GeneralPolicyAddedV2(
    Policy Policy,
    Guid SessionId,
    AggregateId MemoryAggregateId
) : IGeneralPolicyAdded
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var generalPoliciesStateData = (GeneralPoliciesStateData)stateData;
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
