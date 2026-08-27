using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Consolidation.Infrastructure.Persistence;

public sealed class ConsolidationDbContextFactory : IDesignTimeDbContextFactory<ConsolidationDbContext>
{
    public const string ConnectionStringVariable = "ConnectionStrings__Consolidation";

    public ConsolidationDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable)
            ?? throw new InvalidOperationException(
                $"Defina a variável de ambiente {ConnectionStringVariable} para executar comandos do dotnet-ef (veja .env.example).");

        var options = new DbContextOptionsBuilder<ConsolidationDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, ConsolidationDbContext.Schema))
            .Options;

        return new ConsolidationDbContext(options);
    }
}
