using System.Text.RegularExpressions;

namespace PolicyModule.Shared;

public static partial class ToolsPolicyTemplate
{
    public static IReadOnlyList<string> Groups { get; } =
        ["skill", "feature", "policy", "memory", "project", "task", "schedule", "lua_hook", "host", "knowledge"];

    public static string Variable(string group) => "{{" + group + "_scripts}}";

    [GeneratedRegex(@"\{\{[^{}]*\}\}")]
    public static partial Regex Placeholder();

    public static string? Error(string template)
    {
        foreach (Match match in Placeholder().Matches(template))
            if (!Groups.Any(group => Variable(group) == match.Value))
                return $"Unknown tools policy variable {match.Value}.";

        var remaining = Placeholder().Replace(template, "");
        return remaining.Contains("{{") || remaining.Contains("}}")
            ? "Check the braces around tools policy variables."
            : null;
    }
}
