using Microsoft.Extensions.Logging;

namespace Killua.DevKit.Logging;

public sealed record LogEntry(
    DateTimeOffset Timestamp,
    LogLevel Level,
    string Category,
    string Message,
    Exception? Exception = null);

public sealed record LogQuery(
    LogLevel MinimumLevel = LogLevel.Debug,
    string? Text = null,
    int Limit = 200);

/// <summary>Bounded, queryable log buffer. The UI layer can render it later without touching the logging pipeline.</summary>
public interface ILogStore
{
    event EventHandler<LogEntry>? Written;

    IReadOnlyList<LogEntry> Snapshot(int limit = 200);

    IReadOnlyList<LogEntry> Query(LogQuery query);

    void Clear();
}
