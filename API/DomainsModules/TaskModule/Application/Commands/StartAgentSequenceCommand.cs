using ActionModule.Shared;
using ActionModule.Shared.Models;
using TaskModule.Application.DTOs;
using TaskModule.Domain;
using TaskModule.Domain.Events;
using TaskModule.Shared;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;
using SharedModule.Constants;

namespace TaskModule.Application.Commands;

public sealed class StartAgentSequenceCommand(
    StateMachineHandler handler, TaskReader reader, ISandboxSessionValidator sandboxes) : Command<Guid>
{
    public Guid ProjectId { get; set; }
    public List<SequenceStepDto> Steps { get; set; } = [];

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator && executor.SandboxSession is null);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(ProjectId != Guid.Empty && Steps is { Count: > 0 } &&
            Steps.All(sequenceStep => sequenceStep?.Agents is { Count: > 0 } && sequenceStep.Agents.All(sequenceAgent =>
                sequenceAgent is not null && sequenceAgent.SandboxId != Guid.Empty && sequenceAgent.AgentId != Guid.Empty &&
                !string.IsNullOrWhiteSpace(sequenceAgent.Prompt))));

    protected override async Task<Guid> ExecuteInternal(Executor executor)
    {
        var projectId = new ProjectId(ProjectId);
        var stepDefinitions = new List<TaskStepDefinition>();
        foreach (var sequenceStep in Steps)
            stepDefinitions.Add(await CreateStepDefinition(projectId, sequenceStep));

        var taskId = AggregateId.New();
        await handler.ExecuteEvents(new List<EventPayload>
        {
            EventPayload.Create(executor.Id, taskId, StateMachineIds.Tasks, new TaskCreatedV1([.. stepDefinitions])),
            EventPayload.Create(executor.Id, taskId, StateMachineIds.Tasks, new TaskStepStartedV1(1))
        });
        return taskId.Value;
    }

    private async Task<TaskStepDefinition> CreateStepDefinition(ProjectId projectId, SequenceStepDto sequenceStep)
    {
        var agentDefinitions = new List<AgentTaskDefinition>();
        foreach (var sequenceAgent in sequenceStep.Agents)
        {
            var sandbox = new SandboxSession(projectId, new SandboxId(sequenceAgent.SandboxId));
            var agentId = new UserId(sequenceAgent.AgentId);
            if (!await sandboxes.IsCurrent(sandbox, sequenceAgent.AgentId) || await reader.Agent(agentId) is null)
                throw new InvalidOperationException("Choose an active agent in the project's sandbox.");

            agentDefinitions.Add(new AgentTaskDefinition(
                new TaskId(AggregateId.New().Value),
                sandbox.SandboxId,
                agentId,
                sequenceAgent.Prompt,
                null
            )
            {
                IncludeEarlierResults = sequenceAgent.IncludeEarlierResults
            });
        }
        return new TaskStepDefinition([.. agentDefinitions], []);
    }
}
