using ActionModule.Shared.Models;
using SandboxModule.Shared;

namespace SandboxModule.Application.Commands;

/// <summary>Every agent reads and acknowledges only its own queue.</summary>
internal static class AgentQueueAction
{
    public static string QueueOf(Executor executor) => AgentQueue.NameFor(executor.Id.Value);
}
