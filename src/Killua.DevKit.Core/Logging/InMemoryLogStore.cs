using Microsoft.Extensions.Logging;

namespace Killua.DevKit.Logging;

/// <summary>Thread-safe ring buffer exposed both as an <see cref="ILoggerProvider"/> and as <see cref="ILogStore"/>.</summary>
public sealed class InMemoryLogStore(int capacity = 2000) : ILogStore, ILoggerProvider
{
    private readonly Queue<LogEntry> _entries = new();
    private readonly Lock _gate = new();
    private readonly int _capacity = Math.Max(1, capacity);

    public event EventHandler<LogEntry>? Written;

    public ILogger CreateLogger(string categoryName) => new StoreLogger(this, categoryName);

    public void Dispose()
    {
    }

    public void Write(LogEntry entry)
    {
        lock (_gate)
        {
            _entries.Enqueue(entry);
            while (_entries.Count > _capacity)
            {
                _entries.Dequeue();
            }
        }

        Written?.Invoke(this, entry);
    }

    public IReadOnlyList<LogEntry> Snapshot(int limit = 200)
    {
        lock (_gate)
        {
            return [.. _entries.TakeLast(Math.Max(0, limit))];
        }
    }

    public IReadOnlyList<LogEntry> Query(LogQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        lock (_gate)
        {
            return [.. _entries
                .Where(entry => entry.Level >= query.MinimumLevel)
                .Where(entry => query.Text is null ||
                    entry.Message.Contains(query.Text, StringComparison.OrdinalIgnoreCase) ||
                    entry.Category.Contains(query.Text, StringComparison.OrdinalIgnoreCase))
                .TakeLast(Math.Max(0, query.Limit))];
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
        }
    }

    private sealed class StoreLogger(InMemoryLogStore store, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            store.Write(new LogEntry(DateTimeOffset.Now, logLevel, category, formatter(state, exception), exception));
        }
    }
}
