using Consolidation.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Consolidation.IntegrationTests.Projections;

internal sealed class ConsolidationDatabase : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<ConsolidationDbContext> _options;

    public ConsolidationDatabase()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<ConsolidationDbContext>().UseSqlite(_connection).Options;

        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public ConsolidationDbContext CreateContext() => new(_options);

    public void Dispose() => _connection.Dispose();
}
