using EventSourcing.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace PostgreSqlModule.Tests;

/// <summary>Creates an empty database with the full schema and drops it again on dispose.</summary>
internal sealed class TemporaryPostgreSqlDatabase : IAsyncDisposable
{
    private readonly string serverConnectionString;
    private readonly string databaseName;

    private TemporaryPostgreSqlDatabase(
        string serverConnectionString,
        string databaseName
    )
    {
        this.serverConnectionString = serverConnectionString;
        this.databaseName = databaseName;
    }

    public string ConnectionString =>
        new NpgsqlConnectionStringBuilder(serverConnectionString)
        {
            Database = databaseName,
            Pooling = false
        }.ConnectionString;

    public static async Task<TemporaryPostgreSqlDatabase> Create()
    {
        var database = new TemporaryPostgreSqlDatabase(
            PostgreSqlFactAttribute.ServerConnectionString!,
            $"kb_test_{Guid.NewGuid():N}"
        );
        await database.Execute($"CREATE DATABASE \"{database.databaseName}\"");
        await using var dbContext = database.CreateDbContext();
        await dbContext.Database.EnsureCreatedAsync();

        return database;
    }

    public PostgreSqlEventSourcingDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<EventSourcingDbContext>();
        PostgreSqlDbContextOptions.Configure(
            options,
            ConnectionString,
            PostgreSqlModuleDefaults.EventSourcingMigrationsHistoryTable
        );

        return new PostgreSqlEventSourcingDbContext(options.Options);
    }

    public async ValueTask DisposeAsync() =>
        await Execute($"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE)");

    private async Task Execute(string sql)
    {
        var builder = new NpgsqlConnectionStringBuilder(serverConnectionString)
        {
            Database = "postgres",
            Pooling = false
        };
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
