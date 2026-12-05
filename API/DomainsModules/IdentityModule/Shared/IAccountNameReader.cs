namespace IdentityModule.Shared;

/// <summary>
/// Reads account names from the account list projection, so other modules can show
/// who executed an event without depending on the identity module's persistence.
/// </summary>
public interface IAccountNameReader
{
    /// <summary>Display name (or username when it has none) of each requested account that exists.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetNames(
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken = default);
}

public static class AccountNames
{
    public const string Unknown = "Unknown";

    public static string NameOrUnknown(this IReadOnlyDictionary<Guid, string> names, Guid accountId) =>
        names.TryGetValue(accountId, out var name) ? name : Unknown;
}
