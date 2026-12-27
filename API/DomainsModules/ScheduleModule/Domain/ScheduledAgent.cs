using ProjectModule.Shared;
using IdentityModule.Shared;

namespace ScheduleModule.Domain;

public sealed record ScheduledAgent(SandboxId SandboxId, UserId AgentId, string Prompt, bool IncludeEarlierResults);
