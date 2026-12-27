using System.Text.Json;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;
using SandboxModule.Application.DTOs;
using SandboxModule.Shared;
using SharedModule.DistributedMessaging.Publishing;
using TaskModule.Domain;
using TaskModule.Domain.Events;
using TaskModule.Shared;

namespace TaskModule.Application.Hooks;

/// <summary>Queues a started step's scripts for the host runner, on the same folder queues as host actions.</summary>
public sealed class ScriptTaskQueueHook(TaskReader reader, IDeliveryOutbox outbox) : IEventHook
{
    public async Task Execute(EventPayload payload, CancellationToken cancellationToken = default)
    {
        var started = (TaskStepStartedV1)payload.EventData;
        var taskStateData = await reader.GetTaskStateData(new TaskId(payload.EventExecutionInfo.AggregateId.Value));
        foreach (var scriptId in taskStateData.Steps[started.StepNumber - 1].ScriptIds)
        {
            var script = taskStateData.Scripts[scriptId];
            // A repeated delivery must not run a script again.
            if (script.Status == ScriptTaskStatus.Waiting && SequenceProgress.IsInCurrentStep(taskStateData, script))
                Send(taskStateData, script);
        }
    }

    private void Send(TaskStateData taskStateData, ScriptTask script)
    {
        var request = new HostActionRequestDto(
            script.Id.Value, taskStateData.ProjectId.Value, ScriptOutputFolder.RunName, script.RepositoryPath,
            script.Shell, script.Script, ActionWeight.None, TimeSpan.FromMinutes(script.TimeoutMinutes).TotalSeconds,
            ScriptOutputFolder.Of(script), Guid.Empty, Guid.Empty, null, string.Empty, false,
            taskStateData.Id.Value);
        outbox.Send(HostActionQueue.ForRepository(script.RepositoryPath),
            JsonSerializer.Serialize(request, AgentQueueJson.Options));
    }
}
