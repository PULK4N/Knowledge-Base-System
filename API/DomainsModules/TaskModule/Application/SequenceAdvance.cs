using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SharedModule.Constants;
using TaskModule.Domain;
using TaskModule.Domain.Events;

namespace TaskModule.Application;

/// <summary>
/// Decides what follows when an agent or a script of the current step ends. Use it on the state that already
/// includes that end, in the same write, so two parallel ends cannot both miss the last one.
/// </summary>
public static class SequenceAdvance
{
    public static List<EventPayload> Next(EventExecutor executor, TaskStateData taskStateData)
    {
        if (!SequenceProgress.CurrentStepFinished(taskStateData))
            return [];

        IEvent next = !SequenceProgress.CurrentStepSucceeded(taskStateData)
            ? new TaskSequenceFailedV1()
            : taskStateData.CurrentStepNumber == taskStateData.Steps.Count
                ? new TaskSequenceCompletedV1()
                : new TaskStepStartedV1(taskStateData.CurrentStepNumber + 1);
        return [EventPayload.Create(executor, taskStateData.Id, StateMachineIds.Tasks, next)];
    }
}
