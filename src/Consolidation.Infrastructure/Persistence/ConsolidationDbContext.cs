using Consolidation.Application.Entities;
using Microsoft.EntityFrameworkCore;

namespace Consolidation.Infrastructure.Persistence;

public sealed class ConsolidationDbContext(DbContextOptions<ConsolidationDbContext> options) : DbContext(options)
{
    public const string Schema = "consolidation";

    public DbSet<DailyBalance> DailyBalances => Set<DailyBalance>();

    public DbSet<ProcessedTransaction> ProcessedTransactions => Set<ProcessedTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ConsolidationDbContext).Assembly);
    }
}
