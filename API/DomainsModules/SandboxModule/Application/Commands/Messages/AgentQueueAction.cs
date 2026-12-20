using ActionModule.Shared.Models;
using SandboxModule.Shared;

namespace SandboxModule.Application.Commands;

/// <summary>Every agent reads and acknowledges only its own queue.</summary>
internal static class AgentQueueAction
{
    public static bool CanConsume(Executor executor) =>
        executor.SandboxSession is null || executor.IsSandboxSupervisor;

    public static string QueueOf(Executor executor) =>
        executor.SandboxSession is { } session
            ? AgentQueue.ForSandbox(session.SandboxId.Value)
            : AgentQueue.NameFor(executor.Id.Value);
}
