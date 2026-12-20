using ActionModule.Shared.Models;
using AgentTaskModule.Domain;
using IdentityModule.Shared;
using MemoryModule.Domain;

namespace AgentTaskModule.Application;

/// <summary>The session a sandbox agent calls from, and its task when it has one.</summary>
public sealed record CallerSession(MemoryStateData Session, UserId AgentId, AgentTaskStateData? Assignment, AgentTask? Task);

public sealed class CallerSessions(AgentTaskReader reader)
{
    /// <summary>The session must belong to the calling agent in the key's sandbox.</summary>
    public async Task<CallerSession> Resolve(Executor executor, Guid sessionId)
    {
        var agentId = new UserId(executor.Id.Value);
        var session = await reader.Session(sessionId);
        if (executor.SandboxSession is not { } sandbox || session is null || session.IsDeleted ||
            session.AgentId != agentId || session.SandboxId != sandbox.SandboxId)
            throw new UnauthorizedAccessException("This session does not belong to the calling agent.");

        if (session.RootTaskId is not { } rootTaskId)
            return new CallerSession(session, agentId, null, null);
        var assignment = await reader.Assignment(rootTaskId);
        return new CallerSession(session, agentId, assignment, assignment.Find(session.TaskId!.Value));
    }

    public async Task<CallerSession> ResolveWithTask(Executor executor, Guid sessionId)
    {
        var caller = await Resolve(executor, sessionId);
        return caller.Task is null ? throw new InvalidOperationException("This session has no active task.") : caller;
    }
}
