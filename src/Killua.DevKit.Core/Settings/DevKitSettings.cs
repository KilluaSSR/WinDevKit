using CommunityToolkit.Mvvm.ComponentModel;
using Killua.DevKit.Services;

namespace Killua.DevKit.Settings;

public abstract class DevKitSettings : ObservableObject, IDisposable
{
    private readonly ISettingsStore _store;
    private bool _disposed;

    protected DevKitSettings()
        : this(DevKitServices.GetRequiredService<ISettingsStore>())
    {
    }

    protected DevKitSettings(ISettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _store.Changed += OnStoreChanged;
    }

    protected ISettingsStore Store => _store;

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (disposing)
        {
            _store.Changed -= OnStoreChanged;
        }
    }

    protected virtual void OnSettingChanged(string key)
    {
    }

    private void OnStoreChanged(object? sender, SettingChangedEventArgs args) => OnSettingChanged(args.Key);
}
