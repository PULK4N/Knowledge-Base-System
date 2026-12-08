using System.Collections.Immutable;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using FeatureModule.Domain.Models;

namespace FeatureModule.Domain.Events;

public interface IFeaturePlanCopiedToFeature : IEvent;

/// <summary>
/// Copies a completed plan's requirements, definitions of done,
/// scripts, review notes and reviewers to the feature. Each copy has its own ID
/// and an origin pointing to the plan item; the plan keeps its items.
/// </summary>
public sealed record FeaturePlanCopiedToFeatureV1(
    FeaturePlanId PlanId,
    ImmutableArray<CopiedRequirementEntry> Requirements,
    ImmutableArray<CopiedDefinitionOfDoneEntry> DefinitionsOfDone,
    ImmutableArray<CopiedScriptEntry> Scripts,
    ImmutableArray<CopiedReviewNoteEntry> ReviewNotes,
    ImmutableArray<CopiedReviewerEntry> Reviewers,
    Guid SessionId,
    AggregateId MemoryAggregateId
) : IFeaturePlanCopiedToFeature
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var state = (FeatureStateData)stateData;
        var specification = state.Specification;

        foreach (var entry in Requirements)
        {
            specification.Requirements.Add(new Requirement
            {
                Id = entry.Id,
                Type = entry.Type,
                Number = entry.Number,
                Description = entry.Description,
                ExternalId = entry.ExternalId,
                Source = entry.Source,
                Origin = new ItemOrigin(PlanId, entry.OriginId.Value)
            });
            specification.UseRequirementNumber(entry.Type, entry.Number);
        }
        FeaturePlanCopy.AddOtherItems(state, PlanId, DefinitionsOfDone, Scripts, ReviewNotes, Reviewers,
            eventExecutionInfo);

        SpecificationHistory.Record(state, eventExecutionInfo, MemoryAggregateId);
        return state;
    }
}

/// <summary>
/// Copies a completed plan's requirements with their comments, definitions of done,
/// scripts, review notes and reviewers to the feature. Each copy has its own ID
/// and an origin pointing to the plan item; the plan keeps its items.
/// </summary>
public sealed record FeaturePlanCopiedToFeatureV2(
    FeaturePlanId PlanId,
    ImmutableArray<CopiedRequirementEntryV2> Requirements,
    ImmutableArray<CopiedDefinitionOfDoneEntry> DefinitionsOfDone,
    ImmutableArray<CopiedScriptEntry> Scripts,
    ImmutableArray<CopiedReviewNoteEntry> ReviewNotes,
    ImmutableArray<CopiedReviewerEntry> Reviewers,
    Guid SessionId,
    AggregateId MemoryAggregateId
) : IFeaturePlanCopiedToFeature
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var state = (FeatureStateData)stateData;
        var specification = state.Specification;
        foreach (var entry in Requirements)
        {
            specification.Requirements.Add(new Requirement
            {
                Id = entry.Id,
                Type = entry.Type,
                Number = entry.Number,
                Description = entry.Description,
                ExternalId = entry.ExternalId,
                Source = entry.Source,
                Comment = entry.Comment,
                Origin = new ItemOrigin(PlanId, entry.OriginId.Value)
            });
            specification.UseRequirementNumber(entry.Type, entry.Number);
        }
        FeaturePlanCopy.AddOtherItems(state, PlanId, DefinitionsOfDone, Scripts, ReviewNotes, Reviewers,
            eventExecutionInfo);

        SpecificationHistory.Record(state, eventExecutionInfo, MemoryAggregateId);
        return state;
    }
}
