using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using PolicyModule.Domain.Models;

namespace PolicyModule.Domain.Events;

public interface ITopicPolicyUpdated : IEvent;

public readonly record struct TopicPolicyUpdatedV1(
    TopicName TopicName,
    Policy Policy
) : ITopicPolicyUpdated
{
    public object Apply(
        object stateData,
        EventExecutionInfo eventExecutionInfo
    )
    {
        var generalPolicies = (GeneralPoliciesStateData)stateData;
        generalPolicies.Topics[TopicName].UpdatedAt = eventExecutionInfo.Timestamp;
        generalPolicies.Topics[TopicName].Policies[
            Policy.PolicyId
        ] = Policy with { UpdatedAt = eventExecutionInfo.Timestamp };

        return generalPolicies;
    }
}

public readonly record struct TopicPolicyUpdatedV2(
    TopicName TopicName,
    Policy Policy,
    Guid SessionId,
    AggregateId MemoryAggregateId
) : ITopicPolicyUpdated
{
    public object Apply(
        object stateData,
        EventExecutionInfo eventExecutionInfo
    )
    {
        var generalPolicies = (GeneralPoliciesStateData)stateData;
        generalPolicies.Topics[TopicName].UpdatedAt = eventExecutionInfo.Timestamp;
        generalPolicies.Topics[TopicName].Policies[
            Policy.PolicyId
        ] = Policy with { UpdatedAt = eventExecutionInfo.Timestamp };

        generalPolicies.MemoryHistory.Add(
            new MemoryHistoryRecord(
                eventExecutionInfo.EventName,
                eventExecutionInfo.Timestamp,
                eventExecutionInfo.EventExecutor,
                MemoryAggregateId,
                Policy.PolicyId
            )
        );
        return generalPolicies;
    }
}
