using LoyalAnimal.Server.Services.Payments.Transfers;
using LoyalAnimal.Server.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LoyalAnimal.Server.Data.Configurations;

public sealed class PayTrSellerTransferConfiguration
    : IEntityTypeConfiguration<PayTrSellerTransferRecord>
{
    public void Configure(
        EntityTypeBuilder<PayTrSellerTransferRecord> builder)
    {
        builder.ToTable("PayTrSellerTransfers", table =>
{
    table.HasCheckConstraint(
        "CK_PayTrTransfer_Amount",
        PayTrTransferDatabaseConstraints.PositiveAmount);

    table.HasCheckConstraint(
        "CK_PayTrTransfer_Shop",
        PayTrTransferDatabaseConstraints.PositiveShop);

    table.HasCheckConstraint(
        "CK_PayTrTransfer_Payment",
        PayTrTransferDatabaseConstraints.PositivePayment);

    table.HasCheckConstraint(
        "CK_PayTrTransfer_Currency",
        PayTrTransferDatabaseConstraints.Currency);

    table.HasCheckConstraint(
        "CK_PayTrTransfer_Status",
        PayTrTransferDatabaseConstraints.Status);
});

        builder.HasKey(x => x.Id);

        // TRANSFER UTC CONVERSIONS
        builder.Property(x => x.CreatedAtUtc)
            .HasConversion(
                value => value,
                value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

        builder.Property(x => x.ApprovedAtUtc)
            .HasConversion(
                value => value,
                value => value.HasValue
                    ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
                    : (DateTime?)null);

        builder.Property(x => x.StartedAtUtc)
            .HasConversion(
                value => value,
                value => value.HasValue
                    ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
                    : (DateTime?)null);

        builder.Property(x => x.CompletedAtUtc)
            .HasConversion(
                value => value,
                value => value.HasValue
                    ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
                    : (DateTime?)null);


        builder.Property(x => x.Currency)
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(x => x.OperationKey)
            .HasMaxLength(36)
            .IsRequired();

        builder.Property(x => x.ReferenceNo)
            .HasMaxLength(35)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.HasIndex(x => new
        {
            x.ReferenceNo,
            x.IsTestMode
        }).IsUnique();

        builder.HasIndex(x => new
        {
            x.ShopId,
            x.OperationKey,
            x.IsTestMode
        }).IsUnique();

        builder.HasIndex(x => new
        {
            x.PaymentId,
            x.ShopId,
            x.IsTestMode,
            x.Status
        });

        builder.HasOne<PaymentTransaction>()
            .WithMany()
            .HasForeignKey(x => x.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
