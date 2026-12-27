using TaskModule.Domain.Events;
using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace TaskModule.Domain.Validators;

public sealed class TaskStepCanStartValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var taskStateData = (TaskStateData)stateData;
        var number = ((TaskStepStartedV1)payload.EventData).StepNumber;
        var reason = taskStateData switch
        {
            _ when number != taskStateData.CurrentStepNumber + 1 || number > taskStateData.Steps.Count =>
                "Start the next step in order.",
            _ when number == 1 && taskStateData.Status != TaskRunStatus.Waiting =>
                "Only a waiting sequence can start.",
            _ when number > 1 && !SequenceProgress.CurrentStepSucceeded(taskStateData) =>
                "Every agent and script in the current step must finish, and the scripts must succeed.",
            _ => null
        };
        return EventValidationResult.FromPayload(payload, nameof(TaskStepCanStartValidator), reason is null, reason);
    }
}
