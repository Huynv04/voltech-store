// Persistence/Configurations/PaymentTransactionConfiguration.cs
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoltechStore.Domain.Entities;

namespace VoltechStore.Infrastructure.Persistence.Configurations;

public class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("payment_transactions", t =>
        {
            t.HasCheckConstraint("ck_payment_amount", "amount > 0");
        });

        builder.HasKey(pt => pt.Id);

        builder.Property(pt => pt.TxnRef).IsRequired().HasMaxLength(64);
        builder.Property(pt => pt.VnpTransactionNo).HasMaxLength(64);
        builder.Property(pt => pt.Amount).HasPrecision(18, 2);
        builder.Property(pt => pt.BankCode).HasMaxLength(32);
        builder.Property(pt => pt.PayDate).HasMaxLength(20);
        builder.Property(pt => pt.ResponseCode).HasMaxLength(10);
        builder.Property(pt => pt.IsProcessed).HasDefaultValue(false);

        builder.HasIndex(pt => pt.TxnRef).IsUnique();

        builder.HasOne(pt => pt.Order)
            .WithMany(o => o.PaymentTransactions)
            .HasForeignKey(pt => pt.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}