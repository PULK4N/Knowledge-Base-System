using System.Collections.Immutable;

namespace TaskModule.Domain;

public sealed record TaskStepDefinition(ImmutableArray<AgentTaskDefinition> Agents, ImmutableArray<ScriptTaskDefinition> Scripts);
