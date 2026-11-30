using System.Globalization;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace Killua.DevKit.Logging;

public sealed class FileLoggerProvider : ILoggerProvider
{
    private static readonly int s_newLineByteCount = Encoding.UTF8.GetByteCount(Environment.NewLine);

    private readonly string _directory;
    private readonly string _fileName;
    private readonly long _maxBytes;
    private readonly Channel<string> _channel;
    private readonly Task _worker;
    private StreamWriter? _writer;
    private long _written;
    private int _disposed;

    public FileLoggerProvider(string directory, string fileName = "devkit.log", long maxBytes = 4_000_000)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        _directory = directory;
        _fileName = fileName;
        _maxBytes = Math.Max(1024, maxBytes);
        TryOpen();
        _channel = Channel.CreateUnbounded<string>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });
        _worker = Task.Run(ProcessQueueAsync);
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _channel.Writer.TryComplete();
        _worker.GetAwaiter().GetResult();
    }

    private void Enqueue(string line)
    {
        if (Volatile.Read(ref _disposed) == 0)
        {
            _channel.Writer.TryWrite(line);
        }
    }

    private async Task ProcessQueueAsync()
    {
        try
        {
            await foreach (var line in _channel.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                WriteLineCore(line);
            }
        }
        finally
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
            _writer = new StreamWriter(path, append: true, Encoding.UTF8) { AutoFlush = true };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _writer = null;
        }
    }

    private void WriteLineCore(string line)
    {
        if (_writer is null)
        {
            TryOpen();
            if (_writer is null)
            {
                return;
            }
        }

        try
        {
            var byteCount = Encoding.UTF8.GetByteCount(line) + s_newLineByteCount;
            if (_written > 0 && _written + byteCount > _maxBytes)
            {
                Rotate();
                if (_writer is null)
                {
                    return;
                }
            }

            _writer.WriteLine(line);
            _written += byteCount;
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }

    private void Rotate()
    {
        _writer?.Dispose();
        _writer = null;

        var path = Path.Combine(_directory, _fileName);
        var archive = Path.Combine(_directory, _fileName + ".1");

        try
        {
            if (File.Exists(path))
            {
                File.Move(path, archive, overwrite: true);
            }

            _written = 0;
            _writer = new StreamWriter(path, append: true, Encoding.UTF8) { AutoFlush = true };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TryOpen();
        }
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
            ArgumentNullException.ThrowIfNull(formatter);
            if (!IsEnabled(logLevel))
            {
                return;
            }

            var message = formatter(state, exception)
                .Replace("\r\n", " ", StringComparison.Ordinal)
                .Replace('\n', ' ')
                .Replace('\r', ' ');

            var line = string.Create(
                CultureInfo.InvariantCulture,
                $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff} [{logLevel}] {category}: {message}");

            if (exception is not null)
            {
                line += Environment.NewLine + exception;
            }

            provider.Enqueue(line);
        }
    }
}
