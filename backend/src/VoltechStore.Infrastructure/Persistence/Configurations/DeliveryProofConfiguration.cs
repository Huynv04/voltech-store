// Persistence/Configurations/DeliveryProofConfiguration.cs
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoltechStore.Domain.Entities;

namespace VoltechStore.Infrastructure.Persistence.Configurations;

public class DeliveryProofConfiguration : IEntityTypeConfiguration<DeliveryProof>
{
    public void Configure(EntityTypeBuilder<DeliveryProof> builder)
    {
        builder.ToTable("delivery_proofs");

        builder.HasKey(dp => dp.Id);

        builder.Property(dp => dp.ImageUrl).IsRequired().HasMaxLength(500);

        builder.HasOne(dp => dp.Order)
            .WithMany(o => o.DeliveryProofs)
            .HasForeignKey(dp => dp.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(dp => dp.Shipper)
            .WithMany(u => u.UploadedProofs)
            .HasForeignKey(dp => dp.ShipperId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}