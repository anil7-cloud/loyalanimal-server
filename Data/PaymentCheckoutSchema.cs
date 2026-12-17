using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace LoyalAnimal.Server.Data;

public static class PaymentCheckoutSchema
{
    public static async Task InitializeAsync(
        AppDbContext db,
        CancellationToken ct = default)
    {
        var provider = db.Database.ProviderName ?? "";

        bool sqlite = provider.Contains("Sqlite");
        bool postgres = provider.Contains("Npgsql");

        if (!sqlite && !postgres)
            throw new NotSupportedException(
                "Unsupported payment database provider.");

        await using var tx =
            await db.Database.BeginTransactionAsync(ct);

        if (postgres)
        {
            await db.Database.ExecuteSqlRawAsync(
                "LOCK TABLE \"PaymentTransactions\" " +
                "IN ACCESS EXCLUSIVE MODE", ct);
        }

        var columns = new Dictionary<string, string>
        {
            ["CheckoutStatus"] =
                "TEXT NOT NULL DEFAULT 'NotStarted'",

            ["CheckoutStartedAtUtc"] =
                sqlite ? "TEXT NULL" :
                "TIMESTAMP WITH TIME ZONE NULL",

            ["CheckoutCompletedAtUtc"] =
                sqlite ? "TEXT NULL" :
                "TIMESTAMP WITH TIME ZONE NULL",

            ["CheckoutAttemptId"] =
                "TEXT NULL"
        };

        var existing = new HashSet<string>(
            StringComparer.Ordinal);

        var connection = db.Database.GetDbConnection();

        await using (var command =
            connection.CreateCommand())
        {
            command.Transaction =
                tx.GetDbTransaction();

            command.CommandText = sqlite
                ? "PRAGMA table_info('PaymentTransactions')"
                : """
                  SELECT column_name
                  FROM information_schema.columns
                  WHERE table_schema = current_schema()
                  AND table_name = 'PaymentTransactions'
                  """;

            await using var reader =
                await command.ExecuteReaderAsync(ct);

            while (await reader.ReadAsync(ct))
            {
                existing.Add(
                    reader.GetString(sqlite ? 1 : 0));
            }
        }

        if (!existing.Contains("Id"))
            throw new InvalidOperationException(
                "Payment table missing.");

        foreach (var column in columns)
        {
            if (existing.Contains(column.Key))
                continue;

            var sql =
                "ALTER TABLE \"PaymentTransactions\" " +
                "ADD COLUMN \"" + column.Key + "\" " +
                column.Value;

            await db.Database.ExecuteSqlRawAsync(
                sql, ct);
        }

        await tx.CommitAsync(ct);
    }
}
