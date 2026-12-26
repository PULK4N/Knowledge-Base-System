using TaskModule.Shared;
using IdentityModule.Shared;

namespace TaskModule.Domain;

public sealed record SpawnedAgentTask(TaskId Id, UserId AgentId, string Prompt);
