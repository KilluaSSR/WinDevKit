using Microsoft.Win32;

namespace Killua.DevKit.Registry;

/// <summary>
/// Identifies a Windows Registry key location by hive, subkey path, and 32/64-bit view.
/// </summary>
public readonly record struct RegistryPath(RegistryHive Hive, string SubKey, RegistryView View = RegistryView.Default)
{
    public string DisplayName => $"{Hive}\\{SubKey}";

    /// <summary>Gets the abbreviated root hive name (<c>HKCU</c>, <c>HKLM</c>, <c>HKCR</c>, <c>HKU</c>).</summary>
    public string ShortHive => FormatShortHive(Hive);

    /// <summary>Gets the compact display path using the short hive prefix.</summary>
    public string ShortDisplayName => $"{ShortHive}\\{SubKey}";

    /// <summary>Indicates whether writing to this hive generally requires Administrator elevation.</summary>
    public bool RequiresElevation => Hive != RegistryHive.CurrentUser;

    /// <summary>Formats a display descriptor combining the key path and target value name.</summary>
    public string FormatValuePath(string? valueName, bool isKeyTarget = false) =>
        isKeyTarget
            ? $"{ShortDisplayName} [Key]"
            : string.IsNullOrEmpty(valueName)
                ? $"{ShortDisplayName} :: (Default)"
                : $"{ShortDisplayName} :: {valueName}";

    public static RegistryPath CurrentUser(string subKey) => new(RegistryHive.CurrentUser, subKey);

    public static RegistryPath LocalMachine(string subKey) => new(RegistryHive.LocalMachine, subKey);

    /// <summary>Creates an explicit 64-bit view path under <c>HKEY_CURRENT_USER</c>.</summary>
    public static RegistryPath CurrentUser64(string subKey) => new(RegistryHive.CurrentUser, subKey, RegistryView.Registry64);

    /// <summary>Creates an explicit 64-bit view path under <c>HKEY_LOCAL_MACHINE</c>.</summary>
    public static RegistryPath LocalMachine64(string subKey) => new(RegistryHive.LocalMachine, subKey, RegistryView.Registry64);

    public static string FormatShortHive(RegistryHive hive) => hive switch
    {
        RegistryHive.CurrentUser => "HKCU",
        RegistryHive.LocalMachine => "HKLM",
        RegistryHive.ClassesRoot => "HKCR",
        RegistryHive.Users => "HKU",
        RegistryHive.CurrentConfig => "HKCC",
        _ => hive.ToString()
    };
}
