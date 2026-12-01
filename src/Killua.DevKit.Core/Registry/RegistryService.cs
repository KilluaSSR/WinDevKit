using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security;
using Killua.DevKit.Modules;
using Killua.DevKit.Security;
using Microsoft.Win32;

namespace Killua.DevKit.Registry;

[DevKitService]
[SuppressMessage("Performance", "CA1822:Mark members as static")]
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

    /// <summary>
    /// Inspects raw existence, <see cref="RegistryValueKind"/>, unexpanded value, and display summary of a registry target.
    /// </summary>
    public RegistryValueInspection Inspect(RegistryPath path, string valueName = "")
    {
        try
        {
            using var key = OpenKey(path, writable: false);
            if (key is null)
            {
                return new RegistryValueInspection(false, false, null, null, "—");
            }

            var raw = key.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw is null)
            {
                return new RegistryValueInspection(true, false, null, null, "(Default / Unset)");
            }

            var kind = key.GetValueKind(valueName);
            var summary = FormatRawSummary(raw, kind);
            return new RegistryValueInspection(true, true, kind, raw, summary);
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            return new RegistryValueInspection(false, false, null, null, "<Access Denied>");
        }
    }

    /// <summary>
    /// Executes a single declarative <see cref="RegistryMutation"/> against the Windows Registry.
    /// </summary>
    public void Apply(RegistryMutation mutation)
    {
        ArgumentNullException.ThrowIfNull(mutation);

        switch (mutation.Kind)
        {
            case RegistryMutationKind.SetDWord:
                Write(mutation.Path, mutation.ValueName, mutation.IntValue);
                break;

            case RegistryMutationKind.SetUInt32DWord:
                Write(mutation.Path, mutation.ValueName, mutation.UIntValue);
                break;

            case RegistryMutationKind.SetQWord:
                Write(mutation.Path, mutation.ValueName, mutation.LongValue);
                break;

            case RegistryMutationKind.SetString:
                Write(mutation.Path, mutation.ValueName, mutation.StringValue ?? string.Empty);
                break;

            case RegistryMutationKind.DeleteValue:
                DeleteValue(mutation.Path, mutation.ValueName);
                break;

            case RegistryMutationKind.DeleteKeyTree:
                DeleteKey(mutation.Path, recursive: true);
                break;
        }
    }

    /// <summary>
    /// Verifies via live registry read-back whether a <see cref="RegistryMutation"/> matches the current OS state.
    /// </summary>
    public bool Verify(RegistryMutation mutation)
    {
        ArgumentNullException.ThrowIfNull(mutation);

        return mutation.Kind switch
        {
            RegistryMutationKind.SetDWord =>
                TryRead<int>(mutation.Path, mutation.ValueName, out var actualInt) && actualInt == mutation.IntValue,

            RegistryMutationKind.SetUInt32DWord =>
                TryRead<uint>(mutation.Path, mutation.ValueName, out var actualUInt) && actualUInt == mutation.UIntValue,

            RegistryMutationKind.SetQWord =>
                TryRead<long>(mutation.Path, mutation.ValueName, out var actualLong) && actualLong == mutation.LongValue,

            RegistryMutationKind.SetString =>
                TryRead<string>(mutation.Path, mutation.ValueName, out var actualStr) &&
                string.Equals(actualStr, mutation.StringValue ?? string.Empty, StringComparison.Ordinal),

            RegistryMutationKind.DeleteValue =>
                !ValueExists(mutation.Path, mutation.ValueName),

            RegistryMutationKind.DeleteKeyTree =>
                !KeyExists(mutation.Path),

            _ => false
        };
    }

    /// <summary>
    /// Applies a <see cref="RegistryMutation"/> and immediately verifies the resulting physical registry state.
    /// </summary>
    public bool ApplyAndVerify(RegistryMutation mutation)
    {
        Apply(mutation);
        return Verify(mutation);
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
            return raw is not null && TryConvertValue<T>(raw, out var converted) ? converted : fallback;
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

            return TryConvertValue(raw, out value);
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
        catch (Exception exception) when (exception is UnauthorizedAccessException or SecurityException or IOException)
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

    internal void WriteRawKind(RegistryPath path, string name, object value, RegistryValueKind kind)
    {
        try
        {
            using var key = OpenKey(path, writable: true) ?? CreateKeyCore(path);
            key.SetValue(name, value, kind);
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            throw Denied(path, exception);
        }
    }

    private static string FormatRawSummary(object raw, RegistryValueKind kind) => (raw, kind) switch
    {
        (int d, RegistryValueKind.DWord) when d < 0 =>
            string.Create(CultureInfo.InvariantCulture, $"{unchecked((uint)d)} (0x{unchecked((uint)d):X8})"),
        (int d, _) =>
            d.ToString(CultureInfo.InvariantCulture),
        (long q, _) =>
            q.ToString(CultureInfo.InvariantCulture),
        (string s, _) =>
            s.Length == 0 ? "\"\"" : $"\"{s}\"",
        (string[] arr, _) =>
            $"[{string.Join(", ", arr)}]",
        (byte[] bytes, _) =>
            $"byte[{bytes.Length}]",
        _ => raw.ToString() ?? "Present"
    };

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
        uint => RegistryValueKind.DWord,
        long => RegistryValueKind.QWord,
        ulong => RegistryValueKind.QWord,
        string => RegistryValueKind.String,
        Guid => RegistryValueKind.String,
        string[] => RegistryValueKind.MultiString,
        byte[] => RegistryValueKind.Binary,
        Enum @enum => Is64BitEnum(@enum.GetType())
            ? RegistryValueKind.QWord
            : RegistryValueKind.DWord,
        _ => RegistryValueKind.String
    };

    private static object? ToRegistryValue<T>(T value) => value switch
    {
        null => null,
        bool boolean => boolean ? 1 : 0,
        uint unsigned32 => unchecked((int)unsigned32),
        ulong unsigned64 => unchecked((long)unsigned64),
        Guid guid => guid.ToString("D"),
        Enum @enum => ConvertEnumForStorage(@enum),
        _ => value
    };

    private static object ConvertEnumForStorage(Enum @enum) =>
        Type.GetTypeCode(Enum.GetUnderlyingType(@enum.GetType())) switch
        {
            TypeCode.Int64 => (object)Convert.ToInt64(@enum, CultureInfo.InvariantCulture),
            TypeCode.UInt64 => (object)unchecked((long)Convert.ToUInt64(@enum, CultureInfo.InvariantCulture)),
            TypeCode.UInt32 => (object)unchecked((int)Convert.ToUInt32(@enum, CultureInfo.InvariantCulture)),
            _ => (object)Convert.ToInt32(@enum, CultureInfo.InvariantCulture)
        };

    private static bool Is64BitEnum(Type enumType) =>
        Type.GetTypeCode(Enum.GetUnderlyingType(enumType)) is TypeCode.Int64 or TypeCode.UInt64;

    private static bool TryConvertValue<T>(object raw, out T? result)
    {
        if (raw is T typed)
        {
            result = typed;
            return true;
        }

        var targetType = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);

        try
        {
            if (targetType == typeof(string))
            {
                result = (T)(object)raw.ToString()!;
                return true;
            }

            if (targetType == typeof(bool))
            {
                switch (raw)
                {
                    case bool boolean:
                        result = (T)(object)boolean;
                        return true;
                    case int number:
                        result = (T)(object)(number != 0);
                        return true;
                    case long longNumber:
                        result = (T)(object)(longNumber != 0);
                        return true;
                    case string text when bool.TryParse(text, out var parsed):
                        result = (T)(object)parsed;
                        return true;
                    default:
                        result = default;
                        return false;
                }
            }

            if (targetType == typeof(uint) && raw is int signed32)
            {
                result = (T)(object)unchecked((uint)signed32);
                return true;
            }

            if (targetType == typeof(ulong) && raw is long signed64)
            {
                result = (T)(object)unchecked((ulong)signed64);
                return true;
            }

            if (targetType == typeof(string[]))
            {
                result = raw is string[] values ? (T)(object)values : (T)(object)new[] { raw.ToString()! };
                return true;
            }

            if (targetType == typeof(byte[]))
            {
                if (raw is byte[] bytes)
                {
                    result = (T)(object)bytes;
                    return true;
                }

                result = default;
                return false;
            }

            if (targetType == typeof(Guid))
            {
                if (Guid.TryParse(raw.ToString(), out var guid))
                {
                    result = (T)(object)guid;
                    return true;
                }

                result = default;
                return false;
            }

            if (targetType.IsEnum)
            {
                var underlying = Enum.GetUnderlyingType(targetType);
                var converted = underlying == typeof(ulong) && raw is long rawLong
                    ? unchecked((ulong)rawLong)
                    : underlying == typeof(uint) && raw is int rawInt
                        ? unchecked((uint)rawInt)
                        : Convert.ChangeType(raw, underlying, CultureInfo.InvariantCulture);
                result = (T)Enum.ToObject(targetType, converted);
                return true;
            }

            result = (T)Convert.ChangeType(raw, targetType, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or OverflowException or ArgumentException)
        {
            result = default;
            return false;
        }
    }
}
