using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;
using SandboxModule.Shared;

namespace SandboxModule.Domain.Events;

public interface ITaskCreated : IEvent;

public sealed record TaskCreatedV1(ProjectId ProjectId, SandboxId SandboxId, UserId AgentId,
    TaskId RootTaskId, TaskId? ParentTaskId, Guid? ThreadId, Guid? ExecutionId, string Prompt) : ITaskCreated
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var task = (TaskStateData)stateData;
        task.ProjectId = ProjectId;
        task.SandboxId = SandboxId;
        task.AgentId = AgentId;
        task.RootTaskId = RootTaskId;
        task.ParentTaskId = ParentTaskId;
        task.ThreadId = ThreadId;
        task.ExecutionId = ExecutionId;
        task.CreatedAt = eventExecutionInfo.Timestamp;
        task.Attempt = 1;
        task.Prompt = Prompt;
        task.Phase = ParentTaskId is null ? TaskPhase.Running : TaskPhase.Queued;
        return task;
    }
}
