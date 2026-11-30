using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Killua.DevKit.Logging;
using Killua.DevKit.Modules;
using Killua.DevKit.Mvvm;
using Microsoft.Extensions.Logging;

namespace Killua.DevKit.Gallery.Features.Diagnostics;

public sealed record DiagnosticEntryView(
    string Key,
    string Header,
    string Message,
    LogLevel Level);

public sealed record DiagnosticsState(
    string SearchText,
    int LevelIndex,
    string FileLogSummary,
    IReadOnlyList<DiagnosticEntryView> Entries);

public sealed partial class DiagnosticsViewModel : DevKitViewModelBase<DiagnosticsState>
{
    public static readonly string[] LevelLabels =
    [
        "Debug+",
        "Information+",
        "Warning+",
        "Error+"
    ];

    private static readonly LogLevel[] s_levels =
    [
        LogLevel.Debug,
        LogLevel.Information,
        LogLevel.Warning,
        LogLevel.Error
    ];

    private readonly ILogStore _logStore;
    private readonly ILogger<DiagnosticsViewModel> _logger;
    private readonly string _logFilePath;
    private bool _subscribed;
    private int _sequence;

    public DiagnosticsViewModel(
        ILogStore logStore,
        IDevKitEnvironment environment,
        ILogger<DiagnosticsViewModel> logger)
        : base(new DiagnosticsState(
            string.Empty,
            0,
            Path.Combine(environment.DataDirectory, "logs", "devkit.log"),
            []))
    {
        _logStore = logStore;
        _logger = logger;
        _logFilePath = Path.Combine(environment.DataDirectory, "logs", "devkit.log");
    }

    public override void OnNavigatedTo(object? parameter)
    {
        if (!_subscribed)
        {
            _logStore.Written += OnLogWritten;
            _subscribed = true;
        }

        Refresh();
    }

    public override void OnNavigatedFrom()
    {
        if (_subscribed)
        {
            _logStore.Written -= OnLogWritten;
            _subscribed = false;
        }

        base.OnNavigatedFrom();
    }

    public void SetSearchText(string value)
    {
        UpdateState(state => state with { SearchText = value });
        Refresh();
    }

    public void SetLevelIndex(int index)
    {
        UpdateState(state => state with { LevelIndex = Math.Clamp(index, 0, s_levels.Length - 1) });
        Refresh();
    }

    [RelayCommand]
    private void EmitInfo()
    {
        var seq = Interlocked.Increment(ref _sequence);
        LogSampleInfo(_logger, seq);
    }

    [RelayCommand]
    private void EmitWarning()
    {
        var seq = Interlocked.Increment(ref _sequence);
        LogSampleWarning(_logger, seq);
    }

    [RelayCommand]
    private void EmitError()
    {
        var seq = Interlocked.Increment(ref _sequence);
        LogSampleError(_logger, new InvalidOperationException($"Simulated diagnostic fault #{seq}"), seq);
    }

    [RelayCommand]
    private void ClearLogs()
    {
        _logStore.Clear();
        Refresh();
    }

    [RelayCommand]
    private void Refresh()
    {
        var minLevel = s_levels[Math.Clamp(UiState.LevelIndex, 0, s_levels.Length - 1)];
        var filter = string.IsNullOrWhiteSpace(UiState.SearchText) ? null : UiState.SearchText.Trim();
        var queried = _logStore.Query(new LogQuery(minLevel, filter, Limit: 80));

        var views = queried
            .Reverse()
            .Select(static (entry, index) => new DiagnosticEntryView(
                string.Create(CultureInfo.InvariantCulture, $"{entry.Timestamp.Ticks}-{index}"),
                string.Create(CultureInfo.InvariantCulture, $"[{entry.Timestamp:HH:mm:ss.fff}] [{entry.Level}] {entry.Category}"),
                entry.Exception is null ? entry.Message : $"{entry.Message} — {entry.Exception.Message}",
                entry.Level))
            .ToArray();

        var fileSummary = File.Exists(_logFilePath)
            ? string.Create(CultureInfo.InvariantCulture, $"{_logFilePath} ({new FileInfo(_logFilePath).Length} bytes)")
            : $"{_logFilePath} (pending first flush)";

        UpdateState(state => state with
        {
            FileLogSummary = fileSummary,
            Entries = views
        });
    }

    private void OnLogWritten(object? sender, LogEntry entry) => Refresh();

    [LoggerMessage(EventId = 9001, Level = LogLevel.Information, Message = "Interactive telemetry checkpoint #{Sequence} recorded from Diagnostics lab.")]
    private static partial void LogSampleInfo(ILogger logger, int sequence);

    [LoggerMessage(EventId = 9002, Level = LogLevel.Warning, Message = "Simulated latency threshold warning #{Sequence} in Diagnostics lab.")]
    private static partial void LogSampleWarning(ILogger logger, int sequence);

    [LoggerMessage(EventId = 9003, Level = LogLevel.Error, Message = "Simulated recoverable error #{Sequence} captured by ILogStore.")]
    private static partial void LogSampleError(ILogger logger, Exception exception, int sequence);
}
