namespace MemoryModule.Application.Models;

public sealed class SandboxMigrationResult
{
    public int Scanned { get; internal set; }
    public int Assigned { get; internal set; }
    public int AlreadySet { get; internal set; }
    public int Skipped { get; internal set; }
    public int Failed { get; internal set; }
    public Guid? NextCursor { get; internal set; }
    public Dictionary<Guid, string> Issues { get; } = [];
}
