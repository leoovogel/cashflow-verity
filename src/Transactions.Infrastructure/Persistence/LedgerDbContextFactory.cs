using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Transactions.Infrastructure.Persistence;

public sealed class LedgerDbContextFactory : IDesignTimeDbContextFactory<LedgerDbContext>
{
    public const string ConnectionStringVariable = "ConnectionStrings__Ledger";

    public LedgerDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable)
            ?? throw new InvalidOperationException(
                $"Defina a variável de ambiente {ConnectionStringVariable} para executar comandos do dotnet-ef (veja .env.example).");

        var options = new DbContextOptionsBuilder<LedgerDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, LedgerDbContext.Schema))
            .Options;

        return new LedgerDbContext(options);
    }
}
