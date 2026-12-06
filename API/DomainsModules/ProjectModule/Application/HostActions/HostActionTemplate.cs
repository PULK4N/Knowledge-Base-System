using System.Text.RegularExpressions;

namespace ProjectModule.Application.HostActions;

/// <summary>
/// Fills <c>{name}</c> placeholders in a host action's tool response or result message. A known
/// placeholder without a value shows <c>n/a</c>; an unknown one is left as written.
/// </summary>
public static partial class HostActionTemplate
{
    public const string NotAvailable = "n/a";

    public static string Render(string template, IReadOnlyDictionary<string, string?> values) =>
        Placeholder().Replace(
            template,
            match => values.TryGetValue(match.Groups[1].Value, out var value)
                ? string.IsNullOrEmpty(value) ? NotAvailable : value
                : match.Value
        );

    [GeneratedRegex(@"\{([A-Za-z]+)\}")]
    private static partial Regex Placeholder();
}
