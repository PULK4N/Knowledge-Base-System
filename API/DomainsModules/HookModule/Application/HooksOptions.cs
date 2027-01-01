namespace HookModule.Application;

public sealed class HooksOptions
{
    public const string SectionName = "Hooks";

    /// <summary>Limits one run of a hook, including its HTTP requests. Zero means no limit.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>What the scripts receive as <c>config</c>, such as webhook addresses and tokens.</summary>
    public Dictionary<string, string> Values { get; set; } = [];
}
