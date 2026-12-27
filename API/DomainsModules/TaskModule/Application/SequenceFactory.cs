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
        projectId != Guid.Empty && steps is { Count: > 0 } &&
        steps.All(sequenceStep => sequenceStep?.Agents is { Count: > 0 } && sequenceStep.Agents.All(sequenceAgent =>
            sequenceAgent is not null && sequenceAgent.SandboxId != Guid.Empty && sequenceAgent.AgentId != Guid.Empty &&
            !string.IsNullOrWhiteSpace(sequenceAgent.Prompt)));

    public async Task CheckAgents(ProjectId projectId, List<SequenceStepDto> steps)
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

    private static TaskStepDefinition CreateStepDefinition(SequenceStepDto sequenceStep) =>
        new([.. sequenceStep.Agents.Select(sequenceAgent => new AgentTaskDefinition(
            new TaskId(AggregateId.New().Value),
            new SandboxId(sequenceAgent.SandboxId),
            new UserId(sequenceAgent.AgentId),
            sequenceAgent.Prompt,
            null
        ) { IncludeEarlierResults = sequenceAgent.IncludeEarlierResults })], []);
}
