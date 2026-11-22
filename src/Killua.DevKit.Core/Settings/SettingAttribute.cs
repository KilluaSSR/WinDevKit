namespace Killua.DevKit.Settings;

/// <summary>Declares a persisted, observable setting on a partial property of a <c>DevKitSettings</c> derived type.</summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class SettingAttribute : Attribute
{
    /// <summary>Storage key. Defaults to <c>TypeName.PropertyName</c>; set it explicitly to keep data across renames.</summary>
    public string? Key { get; init; }

    public object? Default { get; init; }

    public double Min { get; init; } = double.NaN;

    public double Max { get; init; } = double.NaN;

    public string? Group { get; init; }

    public string? Label { get; init; }

    public string? Description { get; init; }

    public int Order { get; init; }
}

/// <summary>Typed identity of a persisted setting. Declare instances through the <c>[Setting]</c> source generator.</summary>
public sealed class SettingDefinition<T>(string key, T defaultValue)
{
    public string Key { get; } = key ?? throw new ArgumentNullException(nameof(key));

    public T DefaultValue { get; } = defaultValue;
}
