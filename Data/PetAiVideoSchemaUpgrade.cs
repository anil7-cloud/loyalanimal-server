namespace LoyalAnimal.Server.Data;

public static class PetAiVideoSchemaUpgrade
{
    public const string PostgreSqlKeyColumn =
        """
        ALTER TABLE "PetAiVideoJobs"
        ADD COLUMN IF NOT EXISTS
        "IdempotencyKey" character varying(64);
        """;

    public const string PostgreSqlHashColumn =
        """
        ALTER TABLE "PetAiVideoJobs"
        ADD COLUMN IF NOT EXISTS
        "InputSha256" character varying(64);
        """;

    public const string SqliteKeyColumn =
        """
        ALTER TABLE "PetAiVideoJobs"
        ADD COLUMN "IdempotencyKey" TEXT;
        """;

    public const string SqliteHashColumn =
        """
        ALTER TABLE "PetAiVideoJobs"
        ADD COLUMN "InputSha256" TEXT;
        """;

    public const string UniqueIndex =
        """
        CREATE UNIQUE INDEX IF NOT EXISTS
        "IX_PetAiVideoJobs_OwnerUserId_IdempotencyKey"
        ON "PetAiVideoJobs"
        ("OwnerUserId", "IdempotencyKey");
        """;
}
