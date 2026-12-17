using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Data;

public static class StoreSubscriptionOwnershipSchema
{
    public static async Task InitializeAsync(
        AppDbContext db,
        CancellationToken ct = default)
    {
        var sqlite = db.Database.IsSqlite();
        var postgres = db.Database.IsNpgsql();

        if (!sqlite && !postgres)
            throw new NotSupportedException();

        var boolean = sqlite ? "INTEGER" : "BOOLEAN";
        var date = sqlite ? "TEXT" : "TIMESTAMP WITH TIME ZONE";

        var sql = $"""
            CREATE TABLE IF NOT EXISTS "StoreSubscriptionOwners" (
                "Store" VARCHAR(16) NOT NULL,
                "Sandbox" {boolean} NOT NULL,
                "OriginalTransactionId" VARCHAR(512) NOT NULL,
                "UserId" INTEGER NOT NULL CHECK ("UserId" > 0),
                "CreatedAtUtc" {date} NOT NULL,
                PRIMARY KEY (
                    "Store",
                    "Sandbox",
                    "OriginalTransactionId"
                ),
                CHECK ("Store" IN ('Apple','Google'))
            );
            """;

        await db.Database.ExecuteSqlRawAsync(sql, ct);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE INDEX IF NOT EXISTS
            "IX_StoreSubscriptionOwners_UserId"
            ON "StoreSubscriptionOwners" ("UserId");
            """, ct);
    }
}
