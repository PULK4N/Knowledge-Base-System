using ProjectModule.Shared;
using System.Text.Json;
using TaskModule.Domain;
using TaskModule.Domain.Events;
using TaskModule.Shared;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SharedModule.DistributedMessaging.Publishing;

namespace TaskModule.Application.Hooks;

/// <summary>Sends task prompts, compaction and child results to the sandbox queue.</summary>
public sealed class AgentTaskQueueHook(TaskReader reader, IDeliveryOutbox outbox) : IEventHook
{
    public async Task Execute(EventPayload payload, CancellationToken cancellationToken = default)
    {
        var taskStateData = await reader.GetTaskStateData(new TaskId(payload.EventExecutionInfo.AggregateId.Value));
        switch (payload.EventData)
        {
            case TaskStepStartedV1 started when taskStateData.Status == TaskRunStatus.Running &&
                                               taskStateData.CurrentStepNumber == started.StepNumber:
                foreach (var agentTaskId in taskStateData.Steps[started.StepNumber - 1].AgentIds)
                {
                    var agentTask = taskStateData.Agents[agentTaskId];
                    if (agentTask.CurrentAttempt.ThreadId is null)
                        SendTask(taskStateData, agentTask, StepPrompt(taskStateData, agentTask));
                }
                break;
            case AgentTasksSpawnedV1 spawned:
                foreach (var child in spawned.Tasks)
                    SendTask(taskStateData, taskStateData.Agents[child.Id], child.Prompt);
                SendCompact(taskStateData.Agents[spawned.ParentId]);
                break;
            case AgentTaskReopenedV1 reopened:
                var task = taskStateData.Agents[reopened.TaskId];
                SendTask(taskStateData, task, reopened.Prompt);
                SendCompact(taskStateData.Agents[task.ParentId!.Value]);
                break;
            case AgentTaskCompletedV1 completed when taskStateData.Agents[completed.TaskId].ParentId is { } parentId:
                await SendResult(taskStateData, taskStateData.Agents[completed.TaskId], taskStateData.Agents[parentId]);
                break;
        }
    }

    private static string StepPrompt(TaskStateData taskStateData, AgentTask agent)
    {
        var prompt = agent.CurrentAttempt.Prompt!;
        if (!agent.IncludeEarlierResults || taskStateData.CurrentStepNumber == 1)
            return prompt;

        var results = taskStateData.Steps.Take(taskStateData.CurrentStepNumber - 1)
            .SelectMany((taskStep, index) => taskStep.AgentIds
                .Select(agentTaskId => AgentResult(index + 1, taskStateData.Agents[agentTaskId]))
                .Concat(taskStep.ScriptIds
                    .Select(scriptId => ScriptResult(index + 1, taskStateData.Scripts[scriptId]))));
        return $"{prompt}\n\nEarlier step results (JSON data):\n{JsonSerializer.Serialize(results)}";
    }

    private static object AgentResult(int stepNumber, AgentTask agent) => new
    {
        Step = stepNumber,
        TaskId = agent.Id.Value,
        AgentId = agent.AgentId.Value,
        agent.CurrentAttempt.Response
    };

    /// <summary>Earlier scripts all succeeded, or this step would not have started.</summary>
    private static object ScriptResult(int stepNumber, ScriptTask script) => new
    {
        Step = stepNumber,
        TaskId = script.Id.Value,
        script.RepositoryPath,
        ScriptOutput = script.Output,
        FullLog = $"{ScriptOutputFolder.Of(script)}/output.log"
    };

    private void SendTask(TaskStateData taskStateData, AgentTask task, string prompt) =>
        Send(task, new AgentQueueMessage(AgentQueueMessage.TaskKind, task.CurrentAttempt.ThreadId,
            $"Your task ID is {task.Id.Value}.\n\n{prompt}", null)
        {
            AgentId = task.AgentId.Value, RootTaskId = taskStateData.Id.Value, TaskId = task.Id.Value,
            MessageId = taskStateData.CurrentStepNumber > 0 && task.ParentId is null ? task.Id.Value : null
        });

    private void SendCompact(AgentTask parent) =>
        Send(parent, new AgentQueueMessage(AgentQueueMessage.CompactKind, parent.CurrentAttempt.ThreadId, null, null)
        {
            AgentId = parent.AgentId.Value
        });

    private async Task SendResult(TaskStateData taskStateData, AgentTask child, AgentTask parent)
    {
        var remaining = new List<RemainingAgentTask>();
        foreach (var siblingId in parent.Children)
        {
            var sibling = taskStateData.Agents[siblingId];
            if (!sibling.CurrentAttempt.IsCompleted)
                remaining.Add(new RemainingAgentTask(sibling.Id.Value, await AgentName(sibling)));
        }
        var result = new AgentResultMessage(child.Id.Value, await AgentName(child),
            child.CurrentAttempt.Response!, child.Notes.Count, remaining);
        Send(parent, new AgentQueueMessage(AgentQueueMessage.MessageKind, parent.CurrentAttempt.ThreadId, result.ToPrompt(), null)
        {
            AgentId = parent.AgentId.Value
        });
    }

    private async Task<string> AgentName(AgentTask task) =>
        (await reader.Agent(task.AgentId))?.UserName ?? "Deleted agent";

    private void Send(AgentTask recipient, AgentQueueMessage message) =>
        outbox.Send(AgentQueue.ForSandbox(recipient.SandboxId.Value), JsonSerializer.Serialize(message, AgentQueueJson.Options));
}
