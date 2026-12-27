using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;
using SharedModule.Constants;
using TaskModule.Application.DTOs;
using TaskModule.Domain;
using TaskModule.Domain.Events;
using TaskModule.Shared;

namespace TaskModule.Application;

public sealed class SequenceFactory(TaskReader reader, ISandboxSessionValidator sandboxes)
{
    public static bool IsValid(Guid projectId, List<SequenceStepDto> steps) =>
        projectId != Guid.Empty && steps is { Count: > 0 } && steps.All(IsValid);

    /// <summary>Refuses agents that cannot work in their sandbox and folders that are not the project's.</summary>
    public async Task CheckSteps(ProjectId projectId, List<SequenceStepDto> steps)
    {
        await CheckAgents(projectId, steps);
        await CheckScripts(projectId, steps);
    }

    public static List<EventPayload> Start(
        EventExecutor executor, AggregateId taskId, ProjectId projectId, string name, List<SequenceStepDto> steps)
    {
        var created = new TaskCreatedV1([.. steps.Select(CreateStepDefinition)]) { ProjectId = projectId, Name = name };
        return
        [
            EventPayload.Create(executor, taskId, StateMachineIds.Tasks, created),
            EventPayload.Create(executor, taskId, StateMachineIds.Tasks, new TaskStepStartedV1(1))
        ];
    }

    private static bool IsValid(SequenceStepDto sequenceStep) =>
        sequenceStep is { Agents: not null, Scripts: not null } &&
        sequenceStep.Agents.Count + sequenceStep.Scripts.Count > 0 &&
        sequenceStep.Agents.All(sequenceAgent =>
            sequenceAgent is not null && sequenceAgent.SandboxId != Guid.Empty && sequenceAgent.AgentId != Guid.Empty &&
            !string.IsNullOrWhiteSpace(sequenceAgent.Prompt)) &&
        sequenceStep.Scripts.All(sequenceScript =>
            sequenceScript is not null && !string.IsNullOrWhiteSpace(sequenceScript.RepositoryPath) &&
            ScriptShells.All.Contains(sequenceScript.Shell) && !string.IsNullOrWhiteSpace(sequenceScript.Script) &&
            sequenceScript.TimeoutMinutes > 0);

    private async Task CheckAgents(ProjectId projectId, List<SequenceStepDto> steps)
    {
        foreach (var sequenceAgent in steps.SelectMany(sequenceStep => sequenceStep.Agents)
                     .DistinctBy(sequenceAgent => (sequenceAgent.SandboxId, sequenceAgent.AgentId)))
        {
            var sandbox = new SandboxSession(projectId, new SandboxId(sequenceAgent.SandboxId));
            if (!await sandboxes.IsCurrent(sandbox, sequenceAgent.AgentId) ||
                await reader.Agent(new UserId(sequenceAgent.AgentId)) is null)
                throw new InvalidOperationException("Choose an active agent in the project's sandbox.");
        }
    }

    private async Task CheckScripts(ProjectId projectId, List<SequenceStepDto> steps)
    {
        var repositoryPaths = steps.SelectMany(sequenceStep => sequenceStep.Scripts)
            .Select(sequenceScript => sequenceScript.RepositoryPath).ToHashSet();
        if (repositoryPaths.Count == 0)
            return;
        var project = await reader.Project(projectId)
            ?? throw new InvalidOperationException("Choose an existing project.");
        if (!repositoryPaths.IsSubsetOf(project.RepositoryPaths))
            throw new InvalidOperationException("A script runs only in a repository folder of the project.");
    }

    private static TaskStepDefinition CreateStepDefinition(SequenceStepDto sequenceStep) =>
        new([.. sequenceStep.Agents.Select(sequenceAgent => new AgentTaskDefinition(
            new TaskId(AggregateId.New().Value),
            new SandboxId(sequenceAgent.SandboxId),
            new UserId(sequenceAgent.AgentId),
            sequenceAgent.Prompt,
            null
        ) { IncludeEarlierResults = sequenceAgent.IncludeEarlierResults })],
            [.. sequenceStep.Scripts.Select(sequenceScript => new ScriptTaskDefinition(
                new TaskId(AggregateId.New().Value),
                sequenceScript.RepositoryPath,
                sequenceScript.Shell,
                sequenceScript.Script,
                sequenceScript.TimeoutMinutes
            ))]);
}
