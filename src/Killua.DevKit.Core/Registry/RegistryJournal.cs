using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Killua.DevKit.Modules;
using Killua.DevKit.Security;
using Killua.DevKit.Shell;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace Killua.DevKit.Registry;

/// <summary>
/// Persisted pre-modification baseline snapshot for a single Windows Registry target.
/// </summary>
public sealed record RegistryBaselineEntry(
    string KeyId,
    RegistryHive Hive,
    string SubKey,
    RegistryView View,
    string ValueName,
    bool KeyExisted,
    bool ValueExisted,
    RegistryValueKind? ValueKind,
    int? IntData,
    long? LongData,
    string? StringData,
    string[]? MultiStringData,
    string? BinaryBase64,
    DateTimeOffset CapturedAt,
    string SourceId,
    string SourceLabel,
    DateTimeOffset LastModifiedAt);

/// <summary>
/// Outcome of applying and verifying a batch of <see cref="RegistryMutation"/> items.
/// </summary>
public readonly record struct RegistryBatchResult(bool Success, RegistryMutation? FailedMutation);

/// <summary>
/// Captures, persists, and restores pre-modification Windows Registry baselines for safe single or bulk rollback.
/// </summary>
public interface IRegistryJournal
{
    /// <summary>Raised when baselines are recorded or restored.</summary>
    event EventHandler? Changed;

    /// <summary>Returns all recorded baseline snapshots ordered from newest to oldest modification.</summary>
    RegistryBaselineEntry[] GetEntries();

    /// <summary>Captures the current OS registry state prior to a mutation if not already recorded.</summary>
    void CaptureBeforeMutation(RegistryMutation mutation, string sourceId, string? sourceLabel = null);

    /// <summary>Snapshots original values, applies all mutations, verifies live read-back, and optionally broadcasts shell refresh.</summary>
    RegistryBatchResult ApplyVerifiedBatch(
        IReadOnlyList<RegistryMutation> mutations,
        string sourceId,
        string? sourceLabel = null,
        bool broadcastSettingChange = true);

    /// <summary>Restores a single baseline entry back to its original OS state and removes it from the journal.</summary>
    bool Restore(string keyId, bool broadcastSettingChange = true);

    /// <summary>Restores all baseline entries accessible under the current privilege level.</summary>
    (int Restored, int SkippedElevation) RestoreAll(bool broadcastSettingChange = true);
}

/// <summary>
/// Default JSON-backed implementation of <see cref="IRegistryJournal"/> stored inside <see cref="IDevKitEnvironment.DataDirectory"/>.
/// </summary>
[DevKitService(ServiceType = typeof(IRegistryJournal))]
public sealed partial class RegistryJournal : IRegistryJournal
{
    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly RegistryService _registry;
    private readonly ILogger<RegistryJournal> _logger;
    private readonly Lock _gate = new();
    private readonly string _journalPath;
    private readonly Dictionary<string, RegistryBaselineEntry> _entries;

    public event EventHandler? Changed;

    public RegistryJournal(
        RegistryService registry,
        IDevKitEnvironment environment,
        ILogger<RegistryJournal> logger)
    {
        _registry = registry;
        _logger = logger;

        var snapshotsDir = Path.Combine(environment.DataDirectory, "snapshots");
        Directory.CreateDirectory(snapshotsDir);
        _journalPath = Path.Combine(snapshotsDir, "registry-journal.json");
        _entries = LoadFromDisk();
    }

    public RegistryBaselineEntry[] GetEntries()
    {
        lock (_gate)
        {
            return [.. _entries.Values.OrderByDescending(static e => e.LastModifiedAt)];
        }
    }

    public void CaptureBeforeMutation(RegistryMutation mutation, string sourceId, string? sourceLabel = null)
    {
        ArgumentNullException.ThrowIfNull(mutation);

        var keyId = $"{mutation.Path.ShortDisplayName}::{mutation.ValueName}";
        var label = sourceLabel ?? sourceId;
        var now = DateTimeOffset.Now;

        lock (_gate)
        {
            if (_entries.TryGetValue(keyId, out var existing))
            {
                _entries[keyId] = existing with
                {
                    SourceId = sourceId,
                    SourceLabel = label,
                    LastModifiedAt = now
                };
                SaveUnsafe();
                return;
            }

            var isKeyDelete = mutation.Kind == RegistryMutationKind.DeleteKeyTree;
            var inspection = isKeyDelete
                ? new RegistryValueInspection(_registry.KeyExists(mutation.Path), false, null, null, string.Empty)
                : _registry.Inspect(mutation.Path, mutation.ValueName);

            int? intData = null;
            long? longData = null;
            string? strData = null;
            string[]? multiData = null;
            string? binBase64 = null;

            if (inspection.ValueExists && inspection.RawValue is not null)
            {
                switch (inspection.RawValue)
                {
                    case int d:
                        intData = d;
                        break;
                    case long q:
                        longData = q;
                        break;
                    case string[] arr:
                        multiData = arr;
                        break;
                    case byte[] bytes:
                        binBase64 = Convert.ToBase64String(bytes);
                        break;
                    default:
                        strData = inspection.RawValue.ToString();
                        break;
                }
            }

            _entries[keyId] = new RegistryBaselineEntry(
                KeyId: keyId,
                Hive: mutation.Path.Hive,
                SubKey: mutation.Path.SubKey,
                View: mutation.Path.View,
                ValueName: mutation.ValueName,
                KeyExisted: inspection.KeyExists,
                ValueExisted: inspection.ValueExists,
                ValueKind: inspection.ValueKind,
                IntData: intData,
                LongData: longData,
                StringData: strData,
                MultiStringData: multiData,
                BinaryBase64: binBase64,
                CapturedAt: now,
                SourceId: sourceId,
                SourceLabel: label,
                LastModifiedAt: now);

            SaveUnsafe();
        }
    }

    public RegistryBatchResult ApplyVerifiedBatch(
        IReadOnlyList<RegistryMutation> mutations,
        string sourceId,
        string? sourceLabel = null,
        bool broadcastSettingChange = true)
    {
        ArgumentNullException.ThrowIfNull(mutations);

        foreach (var mutation in mutations)
        {
            CaptureBeforeMutation(mutation, sourceId, sourceLabel);
            if (!_registry.ApplyAndVerify(mutation))
            {
                Changed?.Invoke(this, EventArgs.Empty);
                return new RegistryBatchResult(false, mutation);
            }
        }

        if (broadcastSettingChange)
        {
            WindowsShell.BroadcastSettingChange();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return new RegistryBatchResult(true, null);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    public bool Restore(string keyId, bool broadcastSettingChange = true)
    {
        RegistryBaselineEntry? entry;
        lock (_gate)
        {
            if (!_entries.TryGetValue(keyId, out entry))
            {
                return false;
            }
        }

        if (entry.Hive != RegistryHive.CurrentUser && !Elevation.IsElevated)
        {
            return false;
        }

        try
        {
            ApplyRestoreEntry(entry);

            lock (_gate)
            {
                _entries.Remove(keyId);
                SaveUnsafe();
            }

            if (broadcastSettingChange)
            {
                WindowsShell.BroadcastSettingChange();
            }

            LogRestoredBaseline(_logger, keyId);
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }
        catch (Exception ex)
        {
            LogRestoreFailed(_logger, ex, keyId);
            return false;
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    public (int Restored, int SkippedElevation) RestoreAll(bool broadcastSettingChange = true)
    {
        var entries = GetEntries();
        var restored = 0;
        var skipped = 0;

        foreach (var entry in entries)
        {
            if (entry.Hive != RegistryHive.CurrentUser && !Elevation.IsElevated)
            {
                skipped++;
                continue;
            }

            try
            {
                ApplyRestoreEntry(entry);
                lock (_gate)
                {
                    _entries.Remove(entry.KeyId);
                }

                restored++;
            }
            catch (Exception ex)
            {
                LogRestoreBulkWarning(_logger, ex, entry.KeyId);
            }
        }

        lock (_gate)
        {
            SaveUnsafe();
        }

        if (restored > 0)
        {
            if (broadcastSettingChange)
            {
                WindowsShell.BroadcastSettingChange();
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        return (restored, skipped);
    }

    private void ApplyRestoreEntry(RegistryBaselineEntry entry)
    {
        var view = entry.View == RegistryView.Default ? RegistryView.Registry64 : entry.View;
        var path = new RegistryPath(entry.Hive, entry.SubKey, view);

        if (!entry.KeyExisted)
        {
            _registry.DeleteKey(path, recursive: true);
            return;
        }

        if (!entry.ValueExisted)
        {
            _registry.DeleteValue(path, entry.ValueName);
            return;
        }

        var kind = entry.ValueKind ?? RegistryValueKind.String;
        if (entry.IntData is { } d)
        {
            _registry.WriteRawKind(path, entry.ValueName, d, RegistryValueKind.DWord);
        }
        else if (entry.LongData is { } q)
        {
            _registry.WriteRawKind(path, entry.ValueName, q, RegistryValueKind.QWord);
        }
        else if (entry.MultiStringData is { } multi)
        {
            _registry.WriteRawKind(path, entry.ValueName, multi, RegistryValueKind.MultiString);
        }
        else if (entry.BinaryBase64 is { } b64)
        {
            _registry.WriteRawKind(path, entry.ValueName, Convert.FromBase64String(b64), RegistryValueKind.Binary);
        }
        else if (entry.StringData is not null)
        {
            var stringKind = kind is RegistryValueKind.ExpandString ? RegistryValueKind.ExpandString : RegistryValueKind.String;
            _registry.WriteRawKind(path, entry.ValueName, entry.StringData, stringKind);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    private Dictionary<string, RegistryBaselineEntry> LoadFromDisk()
    {
        try
        {
            if (!File.Exists(_journalPath))
            {
                return new Dictionary<string, RegistryBaselineEntry>(StringComparer.OrdinalIgnoreCase);
            }

            var json = File.ReadAllText(_journalPath);
            var list = JsonSerializer.Deserialize<List<RegistryBaselineEntry>>(json, s_jsonOptions) ?? [];
            return list.ToDictionary(static e => e.KeyId, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            LogLoadWarning(_logger, ex);
            return new Dictionary<string, RegistryBaselineEntry>(StringComparer.OrdinalIgnoreCase);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    private void SaveUnsafe()
    {
        try
        {
            var ordered = _entries.Values.OrderByDescending(static e => e.LastModifiedAt).ToList();
            File.WriteAllText(_journalPath, JsonSerializer.Serialize(ordered, s_jsonOptions));
        }
        catch (Exception ex)
        {
            LogSaveWarning(_logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Restored registry baseline {KeyId}")]
    private static partial void LogRestoredBaseline(ILogger logger, string keyId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed restoring registry baseline {KeyId}")]
    private static partial void LogRestoreFailed(ILogger logger, Exception exception, string keyId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not restore registry baseline {KeyId}")]
    private static partial void LogRestoreBulkWarning(ILogger logger, Exception exception, string keyId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not load registry baseline journal; starting fresh.")]
    private static partial void LogLoadWarning(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed saving registry baseline journal.")]
    private static partial void LogSaveWarning(ILogger logger, Exception exception);
}
