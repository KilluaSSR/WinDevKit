using CommunityToolkit.Mvvm.ComponentModel;
using Killua.DevKit.Services;

namespace Killua.DevKit.Settings;

/// <summary>
/// Base class for generated settings classes. Generated properties read and write through the store; this base forwards
/// store changes to <see cref="OnSettingChanged"/> so bindings update.
/// </summary>
public abstract class DevKitSettings : ObservableObject
{
    protected DevKitSettings()
    {
        DevKitServices.GetRequiredService<ISettingsStore>().Changed += OnStoreChanged;
    }

    protected static ISettingsStore Store => DevKitServices.GetRequiredService<ISettingsStore>();

    private void OnStoreChanged(object? sender, SettingChangedEventArgs args) => OnSettingChanged(args.Key);

    protected virtual void OnSettingChanged(string key)
    {
    }
}
