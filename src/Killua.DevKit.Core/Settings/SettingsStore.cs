using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Killua.DevKit.Settings;

public sealed class SettingsStore : ISettingsStore, IAsyncDisposable, IDisposable
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(300);

    private readonly ISettingsBackend _backend;
    private readonly JsonSerializerOptions _json;
    private readonly ILogger<SettingsStore> _logger;
    private readonly Dictionary<string, JsonElement> _raw = new(StringComparer.Ordinal);
    private readonly Dictionary<string, object?> _cache = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private readonly Timer _timer;
    private int _dirty;
    private int _disposed;

    public SettingsStore(ISettingsBackend backend, JsonSerializerOptions json, ILogger<SettingsStore> logger)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _json = json ?? throw new ArgumentNullException(nameof(json));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _timer = new Timer(static state => ((SettingsStore)state!).SaveInBackground(), this, Timeout.Infinite, Timeout.Infinite);
    }

    public event EventHandler<SettingChangedEventArgs>? Changed;

    public T Get<T>(SettingDefinition<T> definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        lock (_gate)
        {
            return GetCore(definition);
        }
    }

    public void Set<T>(SettingDefinition<T> definition, T value)
    {
        ArgumentNullException.ThrowIfNull(definition);

        object? previous;
        lock (_gate)
        {
            previous = GetCore(definition);
            if (EqualityComparer<T>.Default.Equals((T)previous!, value))
            {
                return;
            }

            _raw[definition.Key] = JsonSerializer.SerializeToElement(value, _json);
            _cache[definition.Key] = value;
        }

        ScheduleSave();
        Changed?.Invoke(this, new SettingChangedEventArgs(definition.Key, previous, value));
    }

    public object? GetValue(string key, Type valueType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(valueType);

        lock (_gate)
        {
            return GetValueCore(key, valueType);
        }
    }

    public void SetValue(string key, object? value, Type valueType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(valueType);

        object? previous;
        lock (_gate)
        {
            previous = GetValueCore(key, valueType);
            _raw[key] = JsonSerializer.SerializeToElement(value, valueType, _json);
            _cache[key] = value;
        }

        ScheduleSave();
        Changed?.Invoke(this, new SettingChangedEventArgs(key, previous, value));
    }

    public async ValueTask LoadAsync(CancellationToken cancellationToken = default)
    {
        var data = await _backend.LoadAsync(cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            _raw.Clear();
            _cache.Clear();
            foreach (var (key, element) in data)
            {
                _raw[key] = element;
            }
        }
    }

    public async ValueTask FlushAsync(CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _disposed) == 0)
        {
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
        }

        await PersistAsync(force: true, cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _timer.Change(Timeout.Infinite, Timeout.Infinite);
        if (Volatile.Read(ref _dirty) != 0)
        {
            Task.Run(() => PersistAsync(force: true, CancellationToken.None)).GetAwaiter().GetResult();
        }

        _timer.Dispose();
        _saveGate.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _timer.Change(Timeout.Infinite, Timeout.Infinite);
        await PersistAsync(force: true, CancellationToken.None).ConfigureAwait(false);
        await _timer.DisposeAsync().ConfigureAwait(false);
        _saveGate.Dispose();
    }

    private T GetCore<T>(SettingDefinition<T> definition)
    {
        if (_cache.TryGetValue(definition.Key, out var cached))
        {
            return cached is T typed ? typed : definition.DefaultValue;
        }

        if (!_raw.TryGetValue(definition.Key, out var element))
        {
            return definition.DefaultValue;
        }

        try
        {
            var value = element.Deserialize<T>(_json);
            _cache[definition.Key] = value;
            return value is null ? definition.DefaultValue : value;
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "Setting '{Key}' could not be read; using the declared default.", definition.Key);
            return definition.DefaultValue;
        }
    }

    private object? GetValueCore(string key, Type valueType)
    {
        if (_cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        if (!_raw.TryGetValue(key, out var element))
        {
            return valueType.IsValueType ? Activator.CreateInstance(valueType) : null;
        }

        try
        {
            var value = element.Deserialize(valueType, _json);
            _cache[key] = value;
            return value;
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "Setting '{Key}' could not be read as {Type}.", key, valueType.Name);
            return valueType.IsValueType ? Activator.CreateInstance(valueType) : null;
        }
    }

    private void ScheduleSave()
    {
        Interlocked.Exchange(ref _dirty, 1);
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        try
        {
            _timer.Change(SaveDelay, Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void SaveInBackground() => _ = SaveAsync();

    private async Task SaveAsync()
    {
        try
        {
            await PersistAsync(force: false, CancellationToken.None).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Settings could not be persisted.");
        }
    }

    private async Task PersistAsync(bool force, CancellationToken cancellationToken)
    {
        await _saveGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var wasDirty = Interlocked.Exchange(ref _dirty, 0) != 0;
            if (!force && !wasDirty)
            {
                return;
            }

            IReadOnlyDictionary<string, JsonElement> snapshot;
            lock (_gate)
            {
                snapshot = new Dictionary<string, JsonElement>(_raw, StringComparer.Ordinal);
            }

            await _backend.SaveAsync(snapshot, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _saveGate.Release();
        }
    }
}
