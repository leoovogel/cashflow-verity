using Consolidation.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Consolidation.Infrastructure.Persistence.Configurations;

public sealed class DailyBalanceConfiguration : IEntityTypeConfiguration<DailyBalance>
{
    public void Configure(EntityTypeBuilder<DailyBalance> builder)
    {
        builder.ToTable("daily_balances");

        builder.HasKey(balance => balance.Date);

        builder.Property(balance => balance.Date)
            .HasColumnName("date")
            .ValueGeneratedNever();

        builder.Property(balance => balance.TotalCredits)
            .HasColumnName("total_credits")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(balance => balance.TotalDebits)
            .HasColumnName("total_debits")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(balance => balance.Balance)
            .HasColumnName("balance")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(balance => balance.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();
    }
}
