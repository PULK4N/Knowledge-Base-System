namespace TaskModule.Domain;

public enum TaskRunStatus
{
    Running,
    Completed,
    Waiting,
    /// <summary>A script did not succeed, so the later steps never start.</summary>
    Failed
}
