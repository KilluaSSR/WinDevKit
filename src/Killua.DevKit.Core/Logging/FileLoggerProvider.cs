using System.Globalization;
using Microsoft.Extensions.Logging;

namespace Killua.DevKit.Logging;

/// <summary>
/// Append-only file log with simple size rotation. IO failures disable the sink instead of failing the application.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly string _directory;
    private readonly string _fileName;
    private readonly long _maxBytes;
    private readonly Lock _gate = new();
    private StreamWriter? _writer;
    private long _written;

    public FileLoggerProvider(string directory, string fileName = "devkit.log", long maxBytes = 4_000_000)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = directory;
        _fileName = fileName;
        _maxBytes = Math.Max(1024, maxBytes);
        TryOpen();
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
        lock (_gate)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }

    private void TryOpen()
    {
        try
        {
            Directory.CreateDirectory(_directory);
            var path = Path.Combine(_directory, _fileName);
            _written = File.Exists(path) ? new FileInfo(path).Length : 0;
            _writer = new StreamWriter(path, append: true) { AutoFlush = true };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _writer = null;
        }
    }

    private void WriteLine(string line)
    {
        lock (_gate)
        {
            if (_writer is null)
            {
                return;
            }

            try
            {
                if (_written + line.Length > _maxBytes)
                {
                    Rotate();
                }

                _writer.WriteLine(line);
                _written += line.Length + Environment.NewLine.Length;
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException)
            {
                _writer = null;
            }
        }
    }

    private void Rotate()
    {
        _writer?.Dispose();
        var path = Path.Combine(_directory, _fileName);
        var archive = Path.Combine(_directory, _fileName + ".1");
        File.Move(path, archive, overwrite: true);
        _written = 0;
        _writer = new StreamWriter(path, append: true) { AutoFlush = true };
    }

    private sealed class FileLogger(FileLoggerProvider provider, string category) : ILogger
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

            var line = string.Create(
                CultureInfo.InvariantCulture,
                $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff} [{logLevel}] {category}: {formatter(state, exception)}");

            if (exception is not null)
            {
                line += Environment.NewLine + exception;
            }

            provider.WriteLine(line);
        }
    }
}
