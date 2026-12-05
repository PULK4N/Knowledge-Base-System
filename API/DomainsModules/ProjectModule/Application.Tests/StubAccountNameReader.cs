using IdentityModule.Shared;

namespace ProjectModule.Application.Tests;

internal sealed class StubAccountNameReader(IReadOnlyDictionary<Guid, string>? names = null) : IAccountNameReader
{
    public Task<IReadOnlyDictionary<Guid, string>> GetNames(
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(
            (names ?? new Dictionary<Guid, string>())
                .Where(name => accountIds.Contains(name.Key))
                .ToDictionary(name => name.Key, name => name.Value));
}
