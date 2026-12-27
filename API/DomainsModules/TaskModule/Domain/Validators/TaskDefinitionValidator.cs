using System.Collections.Immutable;
using TaskModule.Domain.Events;
using TaskModule.Shared;
using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace TaskModule.Domain.Validators;

public sealed class TaskDefinitionValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var taskStateData = (TaskStateData)stateData;
        var reason = Check((TaskCreatedV1)payload.EventData, new TaskId(taskStateData.Id.Value));
        return EventValidationResult.FromPayload(payload, nameof(TaskDefinitionValidator), reason is null, reason);
    }

    private static string? Check(TaskCreatedV1 taskCreated, TaskId rootTaskId)
    {
        if (taskCreated.Steps.IsDefaultOrEmpty)
            return "A task needs at least one step.";

        var taskIds = new HashSet<TaskId>();
        foreach (var stepDefinition in taskCreated.Steps)
        {
            if (stepDefinition is null || stepDefinition.Agents.IsDefault || stepDefinition.Scripts.IsDefault ||
                (stepDefinition.Agents.IsEmpty && stepDefinition.Scripts.IsEmpty))
                return "Every step needs at least one agent or script.";

            var isChatStep = taskCreated.Steps.Length == 1 && stepDefinition.Agents.Length == 1 &&
                stepDefinition.Scripts.IsEmpty;
            var reason = CheckAgents(stepDefinition.Agents, rootTaskId, taskIds, isChatStep)
                ?? CheckScripts(stepDefinition.Scripts, rootTaskId, taskIds);
            if (reason is not null)
                return reason;
        }
        return null;
    }

    private static string? CheckAgents(
        ImmutableArray<AgentTaskDefinition> agentDefinitions,
        TaskId rootTaskId,
        HashSet<TaskId> taskIds,
        bool isChatStep
    )
    {
        foreach (var agentDefinition in agentDefinitions)
        {
            if (agentDefinition is null || agentDefinition.AgentId == default || agentDefinition.SandboxId == default)
                return "Every agent needs an account and a sandbox.";
            if (agentDefinition.Id == default || !taskIds.Add(agentDefinition.Id))
                return "Task IDs must be nonempty and unique across all steps.";

            if (agentDefinition.Id == rootTaskId)
            {
                if (!isChatStep || agentDefinition.ThreadId is null || agentDefinition.ThreadId == Guid.Empty ||
                    agentDefinition.Prompt is not null)
                    return "Only a single coordinator with an existing chat thread can use the assignment ID.";
            }
            else if (agentDefinition.ThreadId is not null || string.IsNullOrWhiteSpace(agentDefinition.Prompt))
                return "A predefined agent needs a prompt and cannot already have a thread.";
        }
        return null;
    }

    private static string? CheckScripts(
        ImmutableArray<ScriptTask> taskScripts,
        TaskId rootTaskId,
        HashSet<TaskId> taskIds
    )
    {
        foreach (var taskScript in taskScripts)
        {
            if (taskScript is null || string.IsNullOrWhiteSpace(taskScript.RepositoryPath) ||
                string.IsNullOrWhiteSpace(taskScript.Shell) || string.IsNullOrWhiteSpace(taskScript.Script))
                return "Every script needs a repository path, shell and script text.";
            if (taskScript.Id == rootTaskId || taskScript.Id == default || !taskIds.Add(taskScript.Id))
                return "Script IDs must be nonempty, unique and different from the assignment ID.";
        }
        return null;
    }
}
