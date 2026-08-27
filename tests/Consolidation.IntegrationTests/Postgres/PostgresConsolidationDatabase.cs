using Consolidation.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Consolidation.IntegrationTests.Postgres;

internal sealed class PostgresConsolidationDatabase : IAsyncDisposable
{
    private readonly string _database = $"consolidation_tests_{Guid.CreateVersion7():N}";
    private readonly string _serverConnectionString;
    private readonly DbContextOptions<ConsolidationDbContext> _options;

    private PostgresConsolidationDatabase(string serverConnectionString)
    {
        _serverConnectionString = serverConnectionString;

        var isolated = new NpgsqlConnectionStringBuilder(serverConnectionString) { Database = _database };

        _options = new DbContextOptionsBuilder<ConsolidationDbContext>()
            .UseNpgsql(isolated.ConnectionString)
            .Options;
    }

    public static async Task<PostgresConsolidationDatabase> CreateAsync()
    {
        var serverConnectionString = PostgresProbe.ConnectionString
            ?? throw new InvalidOperationException(PostgresProbe.SkipReason);

        var database = new PostgresConsolidationDatabase(serverConnectionString);

        await database.ExecuteOnServerAsync($"CREATE DATABASE \"{database._database}\"");

        await using var context = database.CreateContext();
        await context.Database.EnsureCreatedAsync();

        return database;
    }

    public ConsolidationDbContext CreateContext() => new(_options);

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();

        await ExecuteOnServerAsync($"DROP DATABASE IF EXISTS \"{_database}\" WITH (FORCE)");
    }

    private async Task ExecuteOnServerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_serverConnectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
