using System.ComponentModel.DataAnnotations;

namespace MemoryModule.API.Requests;

public sealed class SandboxMigrationRequest
{
    [Range(1, 500)]
    public int BatchSize { get; init; }
    public Guid? Cursor { get; init; }
}
