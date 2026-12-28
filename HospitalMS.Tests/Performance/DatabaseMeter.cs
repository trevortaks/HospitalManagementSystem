using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HospitalMS.Tests.Performance;

/// <summary>Counts what the API asks of the database: commands, and the rows it reads from them.</summary>
public sealed class DatabaseMeter : DbCommandInterceptor
{
    private int _queries, _rows;

    /// <summary>The commands since the last <see cref="Reset"/> with their rows, to find the expensive one.</summary>
    public System.Collections.Concurrent.ConcurrentQueue<(int Rows, string Sql)> Commands { get; } = [];

    public (int Queries, int Rows) Reading => (Volatile.Read(ref _queries), Volatile.Read(ref _rows));

    public void Reset()
    {
        (_queries, _rows) = (0, 0);
        Commands.Clear();
    }

    public override ValueTask<InterceptionResult> DataReaderClosingAsync(DbCommand command, DataReaderClosingEventData eventData, InterceptionResult result)
    {
        Count(command, eventData.ReadCount);
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult DataReaderClosing(DbCommand command, DataReaderClosingEventData eventData, InterceptionResult result)
    {
        Count(command, eventData.ReadCount);
        return result;
    }

    private void Count(DbCommand command, int reads)
    {
        Interlocked.Increment(ref _queries);
        Interlocked.Add(ref _rows, reads);
        Commands.Enqueue((reads, command.CommandText));
    }
}
