using Microsoft.Win32;

namespace Killua.DevKit.Registry;

/// <summary>
/// Specifies an atomic Windows Registry mutation kind.
/// </summary>
public enum RegistryMutationKind
{
    SetDWord,
    SetUInt32DWord,
    SetQWord,
    SetString,
    DeleteValue,
    DeleteKeyTree
}

/// <summary>
/// Declarative, verifiable Windows Registry mutation unit.
/// </summary>
public sealed record RegistryMutation(
    RegistryPath Path,
    string ValueName,
    RegistryMutationKind Kind,
    int IntValue = 0,
    uint UIntValue = 0,
    long LongValue = 0,
    string? StringValue = null,
    bool IsPrimaryProbe = true)
{
    public bool RequiresElevation => Path.RequiresElevation;

    public string FullDisplayPath =>
        Path.FormatValuePath(ValueName, isKeyTarget: Kind == RegistryMutationKind.DeleteKeyTree);

    public static RegistryMutation DWord(RegistryPath path, string name, int value, bool probe = true) =>
        new(path, name, RegistryMutationKind.SetDWord, IntValue: value, IsPrimaryProbe: probe);

    public static RegistryMutation UIntDWord(RegistryPath path, string name, uint value, bool probe = true) =>
        new(path, name, RegistryMutationKind.SetUInt32DWord, UIntValue: value, IsPrimaryProbe: probe);

    public static RegistryMutation QWord(RegistryPath path, string name, long value, bool probe = true) =>
        new(path, name, RegistryMutationKind.SetQWord, LongValue: value, IsPrimaryProbe: probe);

    public static RegistryMutation Sz(RegistryPath path, string name, string value, bool probe = true) =>
        new(path, name, RegistryMutationKind.SetString, StringValue: value, IsPrimaryProbe: probe);

    public static RegistryMutation RemoveValue(RegistryPath path, string name, bool probe = true) =>
        new(path, name, RegistryMutationKind.DeleteValue, IsPrimaryProbe: probe);

    public static RegistryMutation RemoveKeyTree(RegistryPath path, bool probe = true) =>
        new(path, string.Empty, RegistryMutationKind.DeleteKeyTree, IsPrimaryProbe: probe);
}

/// <summary>
/// Result of inspecting the live OS state of a registry key/value without modifying it.
/// </summary>
public sealed record RegistryValueInspection(
    bool KeyExists,
    bool ValueExists,
    RegistryValueKind? ValueKind,
    object? RawValue,
    string FormattedSummary);
