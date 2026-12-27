namespace TaskModule.Domain;

public enum ScriptTaskStatus
{
    /// <summary>Its step has not started, or the host runner has not taken it yet.</summary>
    Waiting,
    Running,
    Succeeded,
    Failed,
    TimedOut,
    CouldNotStart,
    /// <summary>The runner stopped while the script was running.</summary>
    Interrupted
}
