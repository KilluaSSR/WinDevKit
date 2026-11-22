using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;

namespace Killua.DevKit.Security;

public enum ElevationKind
{
    Standard,
    AdministratorNotElevated,
    ElevatedAdministrator
}

public sealed record ElevationInfo(
    ElevationKind Kind,
    bool IsAdministrator,
    bool IsElevated,
    bool IsUacEnabled);

public sealed record ElevationRestartResult(bool Started, string? Error);

/// <summary>Process elevation and UAC checks. Write operations to HKLM and protected folders usually require elevation.</summary>
public static class Elevation
{
    private const uint TokenQuery = 0x0008;
    private const int TokenElevation = 20;

    public static ElevationInfo Current
    {
        get
        {
            var administrator = IsAdministrator;
            var elevated = IsElevated;
            var kind = elevated
                ? administrator ? ElevationKind.ElevatedAdministrator : ElevationKind.Standard
                : administrator ? ElevationKind.AdministratorNotElevated : ElevationKind.Standard;

            return new ElevationInfo(kind, administrator, elevated, IsUacEnabled);
        }
    }

    public static bool IsAdministrator
    {
        get
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or InvalidOperationException)
            {
                return false;
            }
        }
    }

    public static bool IsElevated
    {
        get
        {
            if (!OpenProcessToken(GetCurrentProcess(), TokenQuery, out var token))
            {
                return false;
            }

            try
            {
                return GetTokenInformation(token, TokenElevation, out var value, sizeof(int), out _) && value != 0;
            }
            finally
            {
                CloseHandle(token);
            }
        }
    }

    public static bool IsUacEnabled
    {
        get
        {
            try
            {
                var value = Microsoft.Win32.Registry.GetValue(
                    @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System",
                    "EnableLUA",
                    0);

                return value is int enabled && enabled != 0;
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                return false;
            }
        }
    }

    /// <summary>True when a UAC prompt could produce an elevated token for this process.</summary>
    public static bool RequiresElevation => IsUacEnabled && !IsElevated;

    /// <summary>Relaunches the current executable through the <c>runas</c> verb, triggering UAC.</summary>
    public static ElevationRestartResult TryRestartElevated(string? arguments = null, bool wait = false)
    {
        var executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable))
        {
            return new ElevationRestartResult(false, "The current process path is unavailable.");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = true,
            Verb = "runas"
        };

        if (!string.IsNullOrWhiteSpace(arguments))
        {
            startInfo.Arguments = arguments;
        }

        try
        {
            var process = Process.Start(startInfo);
            if (wait)
            {
                process?.WaitForExit();
            }

            return new ElevationRestartResult(true, null);
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == 1223)
        {
            return new ElevationRestartResult(false, "Elevation was cancelled.");
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            return new ElevationRestartResult(false, exception.Message);
        }
    }

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetTokenInformation(
        IntPtr tokenHandle,
        int tokenInformationClass,
        out int tokenInformation,
        int tokenInformationLength,
        out int returnLength);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}
