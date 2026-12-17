using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Data;

public static class GooglePaymentConfirmationSchema
{
    public static async Task InitializeAsync(
        AppDbContext db,
        CancellationToken ct = default)
    {
        var dateType = db.Database.IsSqlite()
            ? "TEXT"
            : db.Database.IsNpgsql()
                ? "TIMESTAMP WITH TIME ZONE"
                : throw new InvalidOperationException(
                    "Unsupported database.");

        var sql = $"""
            CREATE TABLE IF NOT EXISTS
            "GooglePaymentConfirmations"
            (
                "TransactionId" VARCHAR(512) PRIMARY KEY,
                "UserId" INTEGER NOT NULL,
                "ConfirmedAtUtc" {dateType} NOT NULL,
                CHECK ("UserId" > 0)
            );
            """;

        await db.Database.ExecuteSqlRawAsync(sql, ct);
    }
}
