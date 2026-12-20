using Xunit;

namespace PostgreSqlModule.Tests;

/// <summary>
/// A test that needs a real PostgreSQL server. It is skipped unless
/// <see cref="ConnectionStringEnvironmentVariable"/> holds a connection string to a server whose
/// user may create databases, for example
/// <c>Host=localhost;Port=5432;Username=skill_memory;Password=skill_memory</c>.
/// </summary>
public sealed class PostgreSqlFactAttribute : FactAttribute
{
    public const string ConnectionStringEnvironmentVariable =
        "KB_TEST_POSTGRES_CONNECTION_STRING";

    public PostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(ServerConnectionString))
            Skip = $"Set {ConnectionStringEnvironmentVariable} to run PostgreSQL tests.";
    }

    public static string? ServerConnectionString =>
        Environment.GetEnvironmentVariable(ConnectionStringEnvironmentVariable);
}
