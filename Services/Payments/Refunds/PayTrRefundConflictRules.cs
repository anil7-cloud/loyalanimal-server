using Npgsql;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundConflictRules
{
    public static bool IsWriteConflict(Exception e) => IsRetryable(e) ||
        e.GetBaseException() is PostgresException { SqlState: "23505" } ||
        e.GetBaseException() is Microsoft.Data.Sqlite.SqliteException { SqliteErrorCode: 5 or 6 }
            or Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 2067 or 1555 };

    public static bool IsRetryable(Exception exception)
    {
        Exception? current = exception;

        while (current != null)
        {
            if (current is OperationCanceledException)
                return false;

            if (current is PostgresException pg)
            {
                return pg.SqlState is
                    "40001" or "40P01";
            }

            current = current.InnerException;
        }

        return false;
    }
}
