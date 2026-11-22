using System.Text.Json;

namespace Killua.DevKit.Settings;

public sealed class SettingChangedEventArgs(string key, object? oldValue, object? newValue) : EventArgs
{
    public string Key { get; } = key;

    public object? OldValue { get; } = oldValue;

    public object? NewValue { get; } = newValue;
}

[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "Get/Set mirror the store semantics used across the framework.")]
public interface ISettingsStore
{
    event EventHandler<SettingChangedEventArgs>? Changed;

    T Get<T>(SettingDefinition<T> definition);

    void Set<T>(SettingDefinition<T> definition, T value);

    object? GetValue(string key, Type valueType);

    void SetValue(string key, object? value, Type valueType);

    ValueTask LoadAsync(CancellationToken cancellationToken = default);

    ValueTask FlushAsync(CancellationToken cancellationToken = default);
}

/// <summary>Persistence for raw JSON values. One implementation per packaging/OS capability.</summary>
public interface ISettingsBackend
{
    ValueTask<IReadOnlyDictionary<string, JsonElement>> LoadAsync(CancellationToken cancellationToken = default);

    ValueTask SaveAsync(IReadOnlyDictionary<string, JsonElement> values, CancellationToken cancellationToken = default);
}
