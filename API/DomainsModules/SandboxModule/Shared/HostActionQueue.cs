using System.Security.Cryptography;
using System.Text;

namespace SandboxModule.Shared;

/// <summary>
/// Each repository folder has one Artemis queue of host action runs; the runner on the machine that has the
/// folder reads it. The name holds a hash because a path may contain characters a queue name cannot.
/// </summary>
public static class HostActionQueue
{
    public const string Prefix = "knowledge-base.host-actions.";

    public static string ForRepository(string repositoryPath) =>
        Prefix + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(repositoryPath)))[..32].ToLowerInvariant();
}
