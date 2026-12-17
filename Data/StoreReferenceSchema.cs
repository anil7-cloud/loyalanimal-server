using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Data;

public static class StoreReferenceSchema
{
    public static async Task InitializeAsync(
        AppDbContext db,
        CancellationToken ct = default)
    {
        if (!db.Database.IsSqlite() &&
            !db.Database.IsNpgsql())
            throw new NotSupportedException();

        await using var tx =
            await db.Database.BeginTransactionAsync(ct);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "StorePurchaseReferences" (
                "Store" VARCHAR(16) NOT NULL
                    CHECK ("Store" IN ('Apple','Google')),
                "TransactionId" VARCHAR(512) NOT NULL,
                "UserId" INTEGER NOT NULL
                    CHECK ("UserId" > 0),
                "ProtectedReference" TEXT NOT NULL,
                PRIMARY KEY ("Store", "TransactionId")
            );
            """, ct);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE INDEX IF NOT EXISTS
            "IX_StorePurchaseReferences_UserId"
            ON "StorePurchaseReferences" ("UserId");
            """, ct);

        await tx.CommitAsync(ct);
    }
}
