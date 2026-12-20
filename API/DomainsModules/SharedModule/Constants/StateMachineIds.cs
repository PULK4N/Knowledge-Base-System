namespace SharedModule.Constants;

/// <summary>
/// The ID of every state machine YAML. Kept here, not in each module, because commands write
/// events to other modules' streams.
/// </summary>
public static class StateMachineIds
{
    public const string AgentCoordination = "agent-coordination-state-machine";
    public const string Features = "features-state-machine";
    public const string GeneralPolicies = "general-policies-state-machine";
    public const string Identity = "identity-state-machine";
    public const string Memory = "memory-state-machine";
    public const string Project = "project-state-machine";
    public const string RepositoryToProjectMap = "repository-to-project-map-state-machine";
    public const string SessionAggregateMap = "memory-session-aggregate-map-state-machine";
    public const string SandboxMessage = "sandbox-message-state-machine";
    public const string SandboxTask = "sandbox-task-state-machine";
    public const string SandboxRuntime = "sandbox-runtime-state-machine";
    public const string SandboxRequest = "sandbox-request-state-machine";
    public const string Settings = "settings-state-machine";
    public const string Skills = "skills-state-machine";
}
