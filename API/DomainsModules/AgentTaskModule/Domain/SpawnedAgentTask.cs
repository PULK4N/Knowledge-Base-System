using AgentTaskModule.Shared;
using IdentityModule.Shared;

namespace AgentTaskModule.Domain;

public sealed record SpawnedAgentTask(AgentTaskId Id, UserId AgentId, string Prompt);
