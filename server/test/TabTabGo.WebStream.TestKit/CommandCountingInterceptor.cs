using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace TabTabGo.WebStream.TestKit;

/// <summary>Counts the SELECT commands a context sends to the database.</summary>
public class CommandCountingInterceptor : DbCommandInterceptor
{
    private int _selects;

    /// <summary>The number of SELECT commands executed so far.</summary>
    public int Selects => _selects;

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Count(command);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Count(command);
        return base.ReaderExecuting(command, eventData, result);
    }

    private void Count(DbCommand command)
    {
        if (command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
        {
            Interlocked.Increment(ref _selects);
        }
    }
}
