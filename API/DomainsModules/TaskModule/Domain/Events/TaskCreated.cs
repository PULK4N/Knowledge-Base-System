using ProjectModule.Shared;
using System.Collections.Immutable;
using TaskModule.Shared;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace TaskModule.Domain.Events;

public interface ITaskCreated : IEvent;

public sealed record TaskCreatedV1(ImmutableArray<TaskStepDefinition> Steps) : ITaskCreated
{
    public ProjectId ProjectId { get; init; }
    public string Name { get; init; } = string.Empty;

    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        taskStateData.ProjectId = ProjectId;
        taskStateData.Name = Name;
        taskStateData.CreatedAt = eventExecutionInfo.Timestamp;
        foreach (var stepDefinition in Steps)
        {
            var taskStep = new TaskStep();
            taskStateData.Steps.Add(taskStep);
            AddAgents(taskStateData, taskStep, stepDefinition.Agents);
            AddScripts(taskStateData, taskStep, stepDefinition.Scripts);
        }

        taskStateData.Status = taskStateData
            .Agents
            .ContainsKey(new TaskId(taskStateData.Id.Value))
            ? TaskRunStatus.Running
            : TaskRunStatus.Waiting;
        return taskStateData;
    }

    private static void AddAgents(
        TaskStateData taskStateData,
        TaskStep taskStep,
        ImmutableArray<AgentTaskDefinition> agentDefinitions
    )
    {
        foreach (var agentDefinition in agentDefinitions)
        {
            taskStep.AgentIds.Add(agentDefinition.Id);
            taskStateData
                .Agents
                .Add(
                    agentDefinition.Id,
                    new AgentTask
                    {
                        Id = agentDefinition.Id,
                        SandboxId = agentDefinition.SandboxId,
                        AgentId = agentDefinition.AgentId,
                        IncludeEarlierResults = agentDefinition.IncludeEarlierResults,
                        Attempts =
                        [
                            new AgentAttempt
                            {
                                Prompt = agentDefinition.Prompt,
                                ThreadId = agentDefinition.ThreadId
                            }
                        ]
                    }
                );
        }
    }

    private static void AddScripts(
        TaskStateData taskStateData,
        TaskStep taskStep,
        ImmutableArray<ScriptTaskDefinition> scriptDefinitions
    )
    {
        foreach (var scriptDefinition in scriptDefinitions)
        {
            taskStep.ScriptIds.Add(scriptDefinition.Id);
            taskStateData
                .Scripts
                .Add(
                    scriptDefinition.Id,
                    new ScriptTask
                    {
                        Id = scriptDefinition.Id,
                        RepositoryPath = scriptDefinition.RepositoryPath,
                        Shell = scriptDefinition.Shell,
                        Script = scriptDefinition.Script,
                        TimeoutMinutes = scriptDefinition.TimeoutMinutes
                    }
                );
        }
    }
}
