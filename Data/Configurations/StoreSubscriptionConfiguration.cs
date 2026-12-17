using LoyalAnimal.Server.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LoyalAnimal.Server.Data.Configurations;

public sealed class StoreSubscriptionConfiguration
    : IEntityTypeConfiguration<StoreSubscription>
{
    public void Configure(EntityTypeBuilder<StoreSubscription> entity)
    {
        entity.ToTable("StoreSubscriptions");
        entity.HasKey(x => x.Id);

        entity.HasIndex(x => new
        {
            x.Store,
            x.Sandbox,
            x.TransactionId
        }).IsUnique();

        entity.HasIndex(x => new
        {
            x.Store,
            x.Sandbox,
            x.OriginalTransactionId
        });

        entity.HasIndex(x => new
        {
            x.UserId,
            x.ExpiresAtUtc
        });

        entity.Property(x => x.Store)
            .HasMaxLength(16).IsRequired();

        entity.Property(x => x.ProductId)
            .HasMaxLength(128).IsRequired();

        entity.Property(x => x.TransactionId)
            .HasMaxLength(512).IsRequired();

        entity.Property(x => x.OriginalTransactionId)
            .HasMaxLength(512).IsRequired();

        entity.Property(x => x.PurchaseTokenHash)
            .HasMaxLength(64).IsRequired();
    }
}
