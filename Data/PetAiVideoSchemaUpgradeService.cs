using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace LoyalAnimal.Server.Data;

public static class PetAiVideoSchemaUpgradeService
{
    public static async Task UpgradeAsync(
        AppDbContext db,
        CancellationToken cancellationToken = default)
    {
        var provider = db.Database.ProviderName ?? "";

        var sqlite = provider ==
            "Microsoft.EntityFrameworkCore.Sqlite";

        var postgres = provider ==
            "Npgsql.EntityFrameworkCore.PostgreSQL";

        if (!sqlite && !postgres)
        {
            throw new NotSupportedException(
                "Unsupported database provider.");
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        if (sqlite)
        {
            var columns = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            await using (
                var command =
                    db.Database.GetDbConnection()
                        .CreateCommand())
            {
                command.Transaction =
                    transaction.GetDbTransaction();

                command.CommandText =
                    "PRAGMA table_info(PetAiVideoJobs);";

                await using var reader =
                    await command.ExecuteReaderAsync(
                        cancellationToken);

                while (await reader.ReadAsync(
                    cancellationToken))
                {
                    columns.Add(reader.GetString(1));
                }
            }

            if (columns.Count == 0)
            {
                throw new InvalidOperationException(
                    "Video table does not exist.");
            }

            if (!columns.Contains("IdempotencyKey"))
            {
                await db.Database.ExecuteSqlRawAsync(
                    PetAiVideoSchemaUpgrade.SqliteKeyColumn,
                    cancellationToken);
            }

            if (!columns.Contains("InputSha256"))
            {
                await db.Database.ExecuteSqlRawAsync(
                    PetAiVideoSchemaUpgrade.SqliteHashColumn,
                    cancellationToken);
            }
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync(
                PetAiVideoSchemaUpgrade.PostgreSqlKeyColumn,
                cancellationToken);

            await db.Database.ExecuteSqlRawAsync(
                PetAiVideoSchemaUpgrade.PostgreSqlHashColumn,
                cancellationToken);
        }


        if (db.Database.ProviderName ==
            "Microsoft.EntityFrameworkCore.Sqlite")
        {
            var columns = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            await using (var command =
                db.Database.GetDbConnection().CreateCommand())
            {
                command.Transaction =
                    transaction.GetDbTransaction();

                command.CommandText =
                    "PRAGMA table_info(PetAiVideoJobs)";

                await using var reader =
                    await command.ExecuteReaderAsync(
                        cancellationToken);

                while (await reader.ReadAsync(cancellationToken))
                    columns.Add(reader.GetString(1));
            }

            if (!columns.Contains("InputStorageKey"))
                await db.Database.ExecuteSqlRawAsync(
                    "ALTER TABLE PetAiVideoJobs ADD COLUMN InputStorageKey TEXT",
                    cancellationToken);

            if (!columns.Contains("InputMimeType"))
                await db.Database.ExecuteSqlRawAsync(
                    "ALTER TABLE PetAiVideoJobs ADD COLUMN InputMimeType TEXT",
                    cancellationToken);

            if (!columns.Contains("InputSizeBytes"))
                await db.Database.ExecuteSqlRawAsync(
                    "ALTER TABLE PetAiVideoJobs ADD COLUMN InputSizeBytes INTEGER",
                    cancellationToken);
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync(
                """ALTER TABLE "PetAiVideoJobs" ADD COLUMN IF NOT EXISTS "InputStorageKey" character varying(512)""",
                cancellationToken);

            await db.Database.ExecuteSqlRawAsync(
                """ALTER TABLE "PetAiVideoJobs" ADD COLUMN IF NOT EXISTS "InputMimeType" character varying(64)""",
                cancellationToken);

            await db.Database.ExecuteSqlRawAsync(
                """ALTER TABLE "PetAiVideoJobs" ADD COLUMN IF NOT EXISTS "InputSizeBytes" bigint""",
                cancellationToken);
        }

        await db.Database.ExecuteSqlRawAsync(
            """CREATE INDEX IF NOT EXISTS "IX_PetAiVideoJobs_InputStorageKey" ON "PetAiVideoJobs" ("InputStorageKey")""",
            cancellationToken);

        await db.Database.ExecuteSqlRawAsync(
            PetAiVideoSchemaUpgrade.UniqueIndex,
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);
    }
}
