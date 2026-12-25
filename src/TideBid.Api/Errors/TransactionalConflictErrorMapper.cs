using JasperFx;
using JasperFx.Events;
using Npgsql;
using TideBid.BuildingBlocks.Results;

namespace TideBid.Api.Errors;

internal static class TransactionalConflictErrorMapper
{
    internal const string ConflictCode = "Messaging.TransactionalConflict";

    internal const string ConflictMessage = "The change conflicts with the current state. Reload and retry.";

    private const string UniqueViolationSqlState = "23505";

    public static bool TryMap(Exception exception, out Error? error)
    {
        ArgumentNullException.ThrowIfNull(exception);
        error = IsTransactionalConflict(exception)
            ? Error.Conflict(ConflictCode, ConflictMessage)
            : null;
        return error is not null;
    }

    private static bool IsTransactionalConflict(Exception exception)
    {
        var pending = new Stack<Exception>();
        pending.Push(exception);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is ConcurrencyException || current is ExistingStreamIdCollisionException)
            {
                return true;
            }

            if (current is PostgresException postgresException
                && string.Equals(postgresException.SqlState, UniqueViolationSqlState, StringComparison.Ordinal))
            {
                return true;
            }

            if (current.InnerException is not null)
            {
                pending.Push(current.InnerException);
            }

            if (current is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions)
                {
                    pending.Push(inner);
                }
            }
        }

        return false;
    }
}
