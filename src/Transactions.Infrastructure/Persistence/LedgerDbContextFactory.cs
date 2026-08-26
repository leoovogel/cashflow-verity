using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Design;

namespace Transactions.Infrastructure.Persistence;

public sealed class LedgerDbContextFactory : IDesignTimeDbContextFactory<LedgerDbContext>
{
    public const string ConnectionStringVariable = "LEDGER_CONNECTION_STRING";

    private const string LocalDevelopmentConnectionString =
        "Host=localhost;Port=5432;Database=cashflow;Username=cashflow;Password=cashflow";

    public LedgerDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable) ?? LocalDevelopmentConnectionString;

        var options = new DbContextOptionsBuilder<LedgerDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, LedgerDbContext.Schema))
            .Options;

        return new LedgerDbContext(options);
    }
}
