using IdentityModule.Shared;
using ProjectModule.Shared;
using ScheduleModule.Domain;
using TaskModule.Application.DTOs;

namespace ScheduleModule.Application.DTOs;

public sealed record ScheduleInput(
    string Name, Guid ProjectId, string? Cron, string TimeZone, DateTimeOffset? RunAt, List<SequenceStepDto> Steps)
{
    public ScheduleDefinition ToDefinition() =>
        new(Name.Trim(), new ProjectId(ProjectId), Cron?.Trim() ?? string.Empty, TimeZone.Trim(),
            [.. Steps.Select(ToScheduledStep)]);

    private static ScheduledStep ToScheduledStep(SequenceStepDto sequenceStep) =>
        new(
            [.. sequenceStep.Agents.Select(sequenceAgent => new ScheduledAgent(
                new SandboxId(sequenceAgent.SandboxId), new UserId(sequenceAgent.AgentId),
                sequenceAgent.Prompt, sequenceAgent.IncludeEarlierResults))],
            [.. sequenceStep.Scripts.Select(sequenceScript => new ScheduledScript(
                sequenceScript.RepositoryPath, sequenceScript.Shell, sequenceScript.Script,
                sequenceScript.TimeoutMinutes))]);

    public static List<SequenceStepDto> ToSteps(ScheduleDefinition definition) =>
        definition.Steps.Select(scheduledStep => new SequenceStepDto(
            scheduledStep.Agents.Select(scheduledAgent => new SequenceAgentDto(
                scheduledAgent.SandboxId.Value, scheduledAgent.AgentId.Value, scheduledAgent.Prompt,
                scheduledAgent.IncludeEarlierResults)).ToList(),
            scheduledStep.Scripts.Select(scheduledScript => new SequenceScriptDto(
                scheduledScript.RepositoryPath, scheduledScript.Shell, scheduledScript.Script,
                scheduledScript.TimeoutMinutes)).ToList())).ToList();
}
