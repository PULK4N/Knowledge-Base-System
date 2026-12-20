using EventSourcing.Shared.Models;

namespace MemoryModule.Application.Commands;

/// <summary>
/// Finds the mapped repository a folder lies in. The longest mapped path wins, so a folder in a
/// repository nested inside another repository belongs to the inner one, as with
/// <c>git rev-parse --show-toplevel</c>.
/// </summary>
public static class RepositoryPathMatch
{
    public static AggregateId? Longest(IReadOnlyDictionary<string, AggregateId> map, string folder)
    {
        var target = Normalize(folder);
        if (target.Length == 0)
            return null;

        AggregateId? found = null;
        var foundLength = -1;
        foreach (var (path, project) in map)
        {
            var candidate = Normalize(path);
            if (candidate.Length <= foundLength || !Contains(candidate, target))
                continue;
            found = project;
            foundLength = candidate.Length;
        }

        return found;
    }

    private static bool Contains(string repository, string folder)
    {
        var comparison = IsWindowsPath(repository) ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return folder.Equals(repository, comparison)
            || folder.StartsWith(repository.EndsWith('/') ? repository : repository + "/", comparison);
    }

    /// <summary>Windows hooks may send backslashes while the map holds the <c>git</c> form with slashes.</summary>
    private static string Normalize(string path)
    {
        var normalized = path.Trim().Replace('\\', '/');
        return normalized.Length > 1 && !(IsWindowsPath(normalized) && normalized.Length == 3)
            ? normalized.TrimEnd('/')
            : normalized;
    }

    private static bool IsWindowsPath(string path) =>
        path.Length >= 2 && char.IsAsciiLetter(path[0]) && path[1] == ':';
}
