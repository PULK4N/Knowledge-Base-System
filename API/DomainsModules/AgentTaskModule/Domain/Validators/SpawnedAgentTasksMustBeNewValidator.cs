using AgentTaskModule.Domain.Events;
using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace AgentTaskModule.Domain.Validators;

public sealed class SpawnedAgentTasksMustBeNewValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var assignment = (AgentTaskStateData)stateData;
        var tasks = ((AgentTasksSpawnedV1)payload.EventData).Tasks;
        var reason = tasks switch
        {
            { IsDefaultOrEmpty: true } => "Spawn at least one task.",
            _ when tasks.Any(task => string.IsNullOrWhiteSpace(task.Prompt)) => "Every task needs a prompt.",
            _ when tasks.DistinctBy(task => task.Id).Count() != tasks.Length ||
                   tasks.Any(task => assignment.Find(task.Id) is not null) => "Task IDs must be new.",
            _ => null
        };
        return EventValidationResult.FromPayload(payload, nameof(SpawnedAgentTasksMustBeNewValidator),
            reason is null, reason);
    }
}
