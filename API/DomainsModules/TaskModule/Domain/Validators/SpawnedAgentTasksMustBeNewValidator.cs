using TaskModule.Domain.Events;
using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace TaskModule.Domain.Validators;

public sealed class SpawnedAgentTasksMustBeNewValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var taskStateData = (TaskStateData)stateData;
        var tasks = ((AgentTasksSpawnedV1)payload.EventData).Tasks;
        var reason = tasks switch
        {
            { IsDefaultOrEmpty: true } => "Spawn at least one task.",
            _ when tasks.Any(task => string.IsNullOrWhiteSpace(task.Prompt)) => "Every task needs a prompt.",
            _ when tasks.DistinctBy(task => task.Id).Count() != tasks.Length ||
                   tasks.Any(task => taskStateData.Agents.ContainsKey(task.Id) || taskStateData.Scripts.ContainsKey(task.Id))
                => "Task IDs must be new.",
            _ => null
        };
        return EventValidationResult.FromPayload(payload, nameof(SpawnedAgentTasksMustBeNewValidator),
            reason is null, reason);
    }
}
