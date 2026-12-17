using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace LoyalAnimal.Server.Data;

public static class PaymentSchema
{
    public static IReadOnlyList<string> GenerateCommands(
        AppDbContext db)
    {
        var provider = db.Database.ProviderName;

        if (provider != "Microsoft.EntityFrameworkCore.Sqlite" &&
            provider != "Npgsql.EntityFrameworkCore.PostgreSQL")
        {
            throw new NotSupportedException(
                "Unsupported payment database provider.");
        }

        var script = db.Database.GenerateCreateScript();

        var commands = new List<string>();

        var tableFound = false;

        foreach (var part in script.Split(';'))
        {
            var sql = part.Trim();

            if (Regex.IsMatch(
                sql,
                @"^CREATE\s+TABLE\s+""PaymentTransactions""\s*\(",
                RegexOptions.IgnoreCase))
            {
                commands.Add(
                    Regex.Replace(
                        sql,
                        @"^CREATE\s+TABLE\s+",
                        "CREATE TABLE IF NOT EXISTS ",
                        RegexOptions.IgnoreCase) + ";");

                tableFound = true;

                continue;
            }

            if (Regex.IsMatch(
                sql,
                @"^CREATE\s+(UNIQUE\s+)?INDEX\s+",
                RegexOptions.IgnoreCase) &&
                Regex.IsMatch(
                    sql,
                    @"\bON\s+""PaymentTransactions""\s*\(",
                    RegexOptions.IgnoreCase))
            {
                commands.Add(
                    Regex.Replace(
                        sql,
                        @"^CREATE\s+(UNIQUE\s+)?INDEX\s+",
                        "CREATE $1INDEX IF NOT EXISTS ",
                        RegexOptions.IgnoreCase) + ";");
            }
        }

        if (!tableFound)
        {
            throw new InvalidOperationException(
                "Payment table schema was not found.");
        }

        if (!commands.Any(x =>
            x.Contains(
                "CREATE UNIQUE INDEX",
                StringComparison.OrdinalIgnoreCase) &&
            x.Contains("\"MerchantOid\"")))
        {
            throw new InvalidOperationException(
                "Unique payment reference index is missing.");
        }

        return commands;
    }

    public static async Task InitializeAsync(
        AppDbContext db,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var commands = GenerateCommands(db);

        await using var transaction =
            await db.Database.BeginTransactionAsync(ct);

        foreach (var sql in commands)
        {
            await db.Database.ExecuteSqlRawAsync(sql, ct);
        }

        await transaction.CommitAsync(ct);
    }
}
