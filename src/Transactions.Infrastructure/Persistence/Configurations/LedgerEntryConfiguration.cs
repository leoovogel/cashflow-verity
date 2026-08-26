using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Transactions.Domain.Entities;
using Transactions.Domain.ValueObjects;

namespace Transactions.Infrastructure.Persistence.Configurations;

public sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        builder.ToTable("entries");

        builder.HasKey(entry => entry.Id);

        builder.Property(entry => entry.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(entry => entry.TransactionId)
            .HasColumnName("transaction_id")
            .IsRequired();

        builder.Property(entry => entry.Account)
            .HasColumnName("account_id")
            .HasConversion<short>()
            .IsRequired();

        builder.Property(entry => entry.Type)
            .HasColumnName("type")
            .HasConversion<string>()
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(entry => entry.Amount)
            .HasColumnName("amount")
            .HasConversion(amount => amount.Amount, value => Money.From(value))
            .HasPrecision(18, 2)
            .IsRequired();

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(entry => entry.Account)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
