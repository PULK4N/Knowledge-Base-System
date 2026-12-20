using EventSourcing.Shared.Models;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;
using Shared.Interfaces;

namespace SandboxModule.Domain.Validators;

public sealed class TaskTransitionValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var task = (TaskStateData)stateData;
        var valid = payload.EventData switch
        {
            TaskCreatedV1 created => CanCreate(task, created),
            TaskClaimedV1 claim => CanClaim(task, claim),
            TaskThreadBoundV1 binding => task.ThreadId is null && task.ExecutionId == binding.ExecutionId &&
                                         binding.ThreadId != Guid.Empty,
            TaskReopenedV1 retry => task.Terminal && task.ParentTaskId.HasValue && task.ThreadId.HasValue &&
                                    retry.Attempt == task.Attempt + 1 && !string.IsNullOrWhiteSpace(retry.Prompt),
            TaskDelegatedV1 delegation => CanDelegate(task, delegation),
            TaskChildFinishedV1 result => task.Outstanding.TryGetValue(result.ChildId, out var attempt) &&
                attempt == result.Attempt && result.ResultId != Guid.Empty && !task.Results.ContainsKey(result.ResultId),
            TaskTurnEndedV1 outcome => CanEndTurn(task, outcome),
            TaskNoteAddedV1 note => !task.Terminal && task.ThreadId.HasValue && !string.IsNullOrWhiteSpace(note.Content),
            _ => false
        };
        return EventValidationResult.FromPayload(payload, nameof(TaskTransitionValidator), valid,
            valid ? null : "The task state, attempt or outstanding work has changed.");
    }

    private static bool CanCreate(TaskStateData task, TaskCreatedV1 created)
    {
        if (task.Attempt != 0 || created.ProjectId.Value == Guid.Empty || created.SandboxId.Value == Guid.Empty ||
            created.AgentId.Value == Guid.Empty || created.RootTaskId.Value == Guid.Empty)
            return false;

        if (created.ParentTaskId is { } parent)
            return parent.Value != Guid.Empty && parent != task.TaskId && created.RootTaskId != task.TaskId &&
                created.ExecutionId is null && created.ThreadId is null && !string.IsNullOrWhiteSpace(created.Prompt);

        return created.RootTaskId == task.TaskId && created.ExecutionId.GetValueOrDefault() != Guid.Empty &&
            created.ThreadId.GetValueOrDefault() != Guid.Empty;
    }

    private static bool CanClaim(TaskStateData task, TaskClaimedV1 claim)
    {
        if (claim.Attempt != task.Attempt || claim.ExecutionId == Guid.Empty ||
            task.FinishedExecutions.ContainsKey(claim.ExecutionId))
            return false;

        return task.Phase switch
        {
            TaskPhase.Queued => claim.ResultId is null,
            TaskPhase.Waiting => claim.ResultId is null || task.Results.ContainsKey(claim.ResultId.Value),
            _ => false
        };
    }

    private static bool CanDelegate(TaskStateData task, TaskDelegatedV1 delegation)
    {
        if (task.ExecutionId != delegation.ExecutionId || task.Delegated || task.ThreadId is null ||
            delegation.Attempt < 1 || delegation.Children.IsDefaultOrEmpty ||
            delegation.Children.Distinct().Count() != delegation.Children.Length)
            return false;

        var reopening = delegation.Attempt > 1;
        return delegation.Children.All(child => child.Value != Guid.Empty && child != task.TaskId &&
            task.Children.Contains(child) == reopening && !task.Outstanding.ContainsKey(child) &&
            !task.Results.Any(result => result.Value == child && result.Key != task.ProcessingResultId));
    }

    private static bool CanEndTurn(TaskStateData task, TaskTurnEndedV1 outcome)
    {
        if (task.ExecutionId != outcome.ExecutionId)
            return false;
        if (outcome.Phase == TaskPhase.Waiting)
            return true;
        if (task.HasPendingWork || outcome.ResultId == Guid.Empty || string.IsNullOrWhiteSpace(outcome.Response))
            return false;

        return outcome.Phase == TaskPhase.Failed || (outcome.Phase == TaskPhase.Completed &&
            outcome.TurnId.GetValueOrDefault() != Guid.Empty && task.ThreadId.HasValue && !task.Delegated);
    }
}
