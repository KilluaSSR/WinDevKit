using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security;
using Killua.DevKit.Modules;
using Killua.DevKit.Security;
using Microsoft.Win32;

namespace Killua.DevKit.Registry;

/// <summary>
/// Typed registry access with explicit access-denied handling. Prefer this over raw <see cref="RegistryKey"/> calls so
/// HKCU/HKLM permission failures surface as <see cref="DevKitAccessDeniedException"/> instead of random IO errors.
/// </summary>
[DevKitService]
[SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Registered as a DI service.")]
public sealed class RegistryService
{
    public bool KeyExists(RegistryPath path)
    {
        try
        {
            using var key = OpenKey(path, writable: false);
            return key is not null;
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            return false;
        }
    }

    public bool ValueExists(RegistryPath path, string name)
    {
        try
        {
            using var key = OpenKey(path, writable: false);
            return key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not null;
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            return false;
        }
    }

    public T? Read<T>(RegistryPath path, string name, T? fallback = default)
    {
        try
        {
            using var key = OpenKey(path, writable: false);
            if (key is null)
            {
                return fallback;
            }

            var raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            return raw is null ? fallback : ConvertValue<T>(raw) ?? fallback;
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            throw Denied(path, exception);
        }
    }

    public bool TryRead<T>(RegistryPath path, string name, out T? value)
    {
        try
        {
            using var key = OpenKey(path, writable: false);
            if (key is null)
            {
                value = default;
                return false;
            }

            var raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw is null)
            {
                value = default;
                return false;
            }

            value = ConvertValue<T>(raw);
            return value is not null;
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            value = default;
            return false;
        }
    }

    public void Write<T>(RegistryPath path, string name, T value)
    {
        try
        {
            using var key = OpenKey(path, writable: true) ?? CreateKeyCore(path);
            var stored = ToRegistryValue(value);
            if (stored is null)
            {
                key.DeleteValue(name, throwOnMissingValue: false);
                return;
            }

            key.SetValue(name, stored, KindFor(value));
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            throw Denied(path, exception);
        }
    }

    public bool TryWrite<T>(RegistryPath path, string name, T value)
    {
        try
        {
            Write(path, name, value);
            return true;
        }
        catch (DevKitAccessDeniedException)
        {
            return false;
        }
    }

    public void DeleteValue(RegistryPath path, string name)
    {
        try
        {
            using var key = OpenKey(path, writable: true);
            key?.DeleteValue(name, throwOnMissingValue: false);
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            throw Denied(path, exception);
        }
    }

    public bool TryDeleteValue(RegistryPath path, string name)
    {
        try
        {
            DeleteValue(path, name);
            return true;
        }
        catch (DevKitAccessDeniedException)
        {
            return false;
        }
    }

    public void CreateKey(RegistryPath path)
    {
        try
        {
            using var key = CreateKeyCore(path);
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            throw Denied(path, exception);
        }
    }

    public bool TryCreateKey(RegistryPath path)
    {
        try
        {
            CreateKey(path);
            return true;
        }
        catch (DevKitAccessDeniedException)
        {
            return false;
        }
    }

    public void DeleteKey(RegistryPath path, bool recursive = false)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(path.Hive, path.View);
            if (recursive)
            {
                baseKey.DeleteSubKeyTree(path.SubKey, throwOnMissingSubKey: false);
            }
            else
            {
                baseKey.DeleteSubKey(path.SubKey, throwOnMissingSubKey: false);
            }
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            throw Denied(path, exception);
        }
    }

    public bool TryDeleteKey(RegistryPath path, bool recursive = false)
    {
        try
        {
            DeleteKey(path, recursive);
            return true;
        }
        catch (DevKitAccessDeniedException)
        {
            return false;
        }
    }

    public IReadOnlyList<string> GetSubKeyNames(RegistryPath path)
    {
        try
        {
            using var key = OpenKey(path, writable: false);
            return key?.GetSubKeyNames() ?? [];
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            return [];
        }
    }

    public IReadOnlyList<string> GetValueNames(RegistryPath path)
    {
        try
        {
            using var key = OpenKey(path, writable: false);
            return key?.GetValueNames() ?? [];
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            return [];
        }
    }

    private static RegistryKey? OpenKey(RegistryPath path, bool writable)
    {
        using var baseKey = RegistryKey.OpenBaseKey(path.Hive, path.View);
        return baseKey.OpenSubKey(path.SubKey, writable);
    }

    private static RegistryKey CreateKeyCore(RegistryPath path)
    {
        using var baseKey = RegistryKey.OpenBaseKey(path.Hive, path.View);
        return baseKey.CreateSubKey(path.SubKey, writable: true)
            ?? throw new IOException($"Could not create registry key '{path.DisplayName}'.");
    }

    private static DevKitAccessDeniedException Denied(RegistryPath path, Exception exception) =>
        new(
            AccessResource.Registry,
            path.DisplayName,
            Elevation.RequiresElevation,
            $"Access denied to registry key '{path.DisplayName}'.",
            exception);

    private static bool IsAccessFailure(Exception exception) =>
        exception is UnauthorizedAccessException or SecurityException or IOException;

    private static RegistryValueKind KindFor<T>(T value) => value switch
    {
        bool => RegistryValueKind.DWord,
        int => RegistryValueKind.DWord,
        long => RegistryValueKind.QWord,
        string => RegistryValueKind.String,
        string[] => RegistryValueKind.MultiString,
        byte[] => RegistryValueKind.Binary,
        Enum @enum => Type.GetTypeCode(Enum.GetUnderlyingType(@enum.GetType())) == TypeCode.Int64
            ? RegistryValueKind.QWord
            : RegistryValueKind.DWord,
        _ => RegistryValueKind.String
    };

    private static object? ToRegistryValue<T>(T value) => value switch
    {
        null => null,
        bool boolean => boolean ? 1 : 0,
        Enum @enum => Convert.ToInt64(@enum, CultureInfo.InvariantCulture),
        _ => value
    };

    private static T? ConvertValue<T>(object raw)
    {
        if (raw is T typed)
        {
            return typed;
        }

        var targetType = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);

        try
        {
            if (targetType == typeof(string))
            {
                return (T)(object)raw.ToString()!;
            }

            if (targetType == typeof(bool))
            {
                return (T)(object)(raw switch
                {
                    bool boolean => boolean,
                    int number => number != 0,
                    string text => bool.TryParse(text, out var parsed) && parsed,
                    _ => false
                });
            }

            if (targetType == typeof(string[]))
            {
                return raw is string[] values ? (T)(object)values : (T)(object)new[] { raw.ToString()! };
            }

            if (targetType == typeof(byte[]))
            {
                return raw is byte[] bytes ? (T)(object)bytes : default;
            }

            if (targetType == typeof(Guid))
            {
                return (T)(object)Guid.Parse(raw.ToString()!);
            }

            if (targetType.IsEnum)
            {
                return (T)Enum.ToObject(targetType, raw);
            }

            return (T)System.Convert.ChangeType(raw, targetType, CultureInfo.InvariantCulture);
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or OverflowException or ArgumentException)
        {
            return default;
        }
    }
}
