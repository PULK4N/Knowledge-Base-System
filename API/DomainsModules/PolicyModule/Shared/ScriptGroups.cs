using System.Reflection;

namespace PolicyModule.Shared;

public static class ScriptGroups
{
    private static readonly List<string> Paths = typeof(ScriptGroups).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Where(attribute => attribute.Key == "AgentScript")
        .SelectMany(attribute => attribute.Value!.Split('|'))
        .Select(path => path.Replace('\\', '/'))
        .Where(path => ToolsPolicyTemplate.Groups.Contains(path.Split('/')[0]))
        .Order(StringComparer.Ordinal)
        .ToList();

    public static IReadOnlyDictionary<string, string> Variables { get; } =
        ToolsPolicyTemplate.Groups.ToDictionary(
            ToolsPolicyTemplate.Variable,
            group => Tree(Paths.Where(path => path.StartsWith(group + "/", StringComparison.Ordinal)), null)
        );

    public static string Expand(string template) =>
        ToolsPolicyTemplate.Placeholder()
            .Replace(template, match => Variables[match.Value])
            .Trim();

    private static string Tree(IEnumerable<string> paths, string? indent)
    {
        var entries = paths.GroupBy(path => path.Split('/')[0]).ToList();
        var lines = new List<string>();
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            var last = index == entries.Count - 1;
            var root = indent is null;
            var directory = entry.First().Contains('/');
            var branch = root ? "" : last ? "└── " : "├── ";
            lines.Add(indent + branch + entry.Key + (directory ? "/" : ""));
            if (directory)
                lines.Add(Tree(
                    entry.Select(path => path[(entry.Key.Length + 1)..]),
                    root ? "" : indent + (last ? "    " : "│   ")
                ));
        }
        return string.Join("\n", lines);
    }
}
