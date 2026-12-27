using SandboxModule.Application;
using TaskModule.Domain;

namespace TaskModule.Application;

/// <summary>Where the runner writes a script's files, relative to its repository folder.</summary>
public static class ScriptOutputFolder
{
    public const string RunName = "script";

    public static string Of(ScriptTask script) =>
        ".sandbox/" + HostActionOutput.FolderName(RunName, script.Id.Value);
}
