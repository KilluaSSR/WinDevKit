using Microsoft.Win32;

namespace Killua.DevKit.Registry;

public readonly record struct RegistryPath(RegistryHive Hive, string SubKey, RegistryView View = RegistryView.Default)
{
    public string DisplayName => $"{Hive}\\{SubKey}";

    public static RegistryPath CurrentUser(string subKey) => new(RegistryHive.CurrentUser, subKey);

    public static RegistryPath LocalMachine(string subKey) => new(RegistryHive.LocalMachine, subKey);
}
