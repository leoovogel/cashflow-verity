using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Transactions.Infrastructure.Persistence;

namespace Transactions.IntegrationTests.Persistence;

internal sealed class LedgerDatabase : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<LedgerDbContext> _options;

    public LedgerDatabase()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<LedgerDbContext>().UseSqlite(_connection).Options;

        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public LedgerDbContext CreateContext() => new(_options);

    public void Dispose() => _connection.Dispose();
}
