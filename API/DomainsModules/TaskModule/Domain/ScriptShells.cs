using System.Collections.Immutable;

namespace TaskModule.Domain;

/// <summary>The shells the host runner can start.</summary>
public static class ScriptShells
{
    public static readonly ImmutableArray<string> All = ["bash", "pwsh"];
}
