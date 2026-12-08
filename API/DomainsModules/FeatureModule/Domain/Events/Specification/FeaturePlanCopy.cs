using System.Collections.Immutable;
using EventSourcing.Shared.Models;
using FeatureModule.Domain.Models;

namespace FeatureModule.Domain.Events;

/// <summary>Adds the copied items that every version of the plan copy event shares.</summary>
internal static class FeaturePlanCopy
{
    internal static void AddOtherItems(
        FeatureStateData state,
        FeaturePlanId planId,
        ImmutableArray<CopiedDefinitionOfDoneEntry> definitionsOfDone,
        ImmutableArray<CopiedScriptEntry> scripts,
        ImmutableArray<CopiedReviewNoteEntry> reviewNotes,
        ImmutableArray<CopiedReviewerEntry> reviewers,
        EventExecutionInfo eventExecutionInfo)
    {
        var specification = state.Specification;
        ItemOrigin Origin(Guid planItemId) => new(planId, planItemId);

        foreach (var entry in definitionsOfDone)
        {
            specification.DefinitionsOfDone.Add(new DefinitionOfDone
            {
                Id = entry.Id,
                Number = entry.Number,
                Description = entry.Description,
                RequirementIds = entry.RequirementIds.ToList(),
                State = entry.State,
                StateDescription = entry.StateDescription,
                StateCheckedAt = entry.StateCheckedAt,
                Origin = Origin(entry.OriginId.Value)
            });
            specification.UseDefinitionOfDoneNumber(entry.Number);
        }
        foreach (var entry in scripts)
            specification.Scripts.Add(new Script
            {
                Id = entry.Id,
                Path = entry.Path,
                DefinitionOfDoneIds = entry.DefinitionOfDoneIds.ToList(),
                Snapshot = entry.Snapshot,
                Origin = Origin(entry.OriginId.Value)
            });
        foreach (var entry in reviewNotes)
            state.ReviewNotes.Add(new FeatureReviewNote
            {
                Id = entry.Id,
                Title = entry.Title,
                Content = entry.Content,
                Origin = Origin(entry.OriginId.Value),
                CreatedAt = eventExecutionInfo.Timestamp,
                UpdatedAt = eventExecutionInfo.Timestamp
            });
        foreach (var entry in reviewers)
            state.Reviewers.Add(new FeatureReviewer
            {
                Id = entry.Id,
                Title = entry.Title,
                Description = entry.Description,
                ReviewLevel = entry.ReviewLevel,
                Origin = Origin(entry.OriginId.Value),
                CreatedAt = eventExecutionInfo.Timestamp,
                UpdatedAt = eventExecutionInfo.Timestamp
            });
    }
}
