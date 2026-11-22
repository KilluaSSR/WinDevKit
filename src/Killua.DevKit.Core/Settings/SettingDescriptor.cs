namespace Killua.DevKit.Settings;

public enum SettingValueKind
{
    Toggle,
    Text,
    Number,
    Slider,
    Choice,
    Custom
}

/// <summary>Describes a generated setting for metadata-driven tooling. Does not perform IO.</summary>
public sealed record SettingDescriptor(
    string Key,
    string PropertyName,
    Type OwnerType,
    Type ValueType,
    SettingValueKind Kind,
    object? DefaultValue = null,
    double Min = double.NaN,
    double Max = double.NaN,
    string? Group = null,
    string? Label = null,
    string? Description = null,
    int Order = 0);
