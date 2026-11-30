using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;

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

public static class Elevation
{
    private const uint TokenQuery = 0x0008;
    private const int TokenElevationType = 18;
    private const int TokenElevation = 20;
    private const int TokenElevationTypeFull = 2;
    private const int TokenElevationTypeLimited = 3;

    public static ElevationInfo Current
    {
        get
        {
            var elevationType = ReadTokenInt32(TokenElevationType);
            var elevated = elevationType == TokenElevationTypeFull || ReadTokenInt32(TokenElevation) != 0;
            var uacEnabled = IsUacEnabled;

            if (elevationType == TokenElevationTypeFull)
            {
                return new ElevationInfo(ElevationKind.ElevatedAdministrator, IsAdministrator: true, IsElevated: true, uacEnabled);
            }

            if (elevationType == TokenElevationTypeLimited)
            {
                return new ElevationInfo(ElevationKind.AdministratorNotElevated, IsAdministrator: true, IsElevated: false, uacEnabled);
            }

            var administrator = HasAdministratorGroupMembership();
            var kind = administrator
                ? elevated ? ElevationKind.ElevatedAdministrator : ElevationKind.AdministratorNotElevated
                : ElevationKind.Standard;

            return new ElevationInfo(kind, administrator, elevated, uacEnabled);
        }
    }

    public static bool IsAdministrator => Current.IsAdministrator;

    public static bool IsElevated => ReadTokenInt32(TokenElevation) != 0;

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

    public static bool RequiresElevation => IsUacEnabled && !IsElevated;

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
            using var process = Process.Start(startInfo);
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

    private static bool HasAdministratorGroupMembership()
    {
        if (ReadTokenInt32(TokenElevationType) is TokenElevationTypeFull or TokenElevationTypeLimited)
        {
            return true;
        }

        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            if (new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            {
                return true;
            }

            var adminSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            return identity.Groups?.Contains(adminSid) == true;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or InvalidOperationException or SystemException)
        {
            return false;
        }
    }

    private static int ReadTokenInt32(int tokenInfoClass)
    {
        if (!OpenProcessToken(GetCurrentProcess(), TokenQuery, out var token))
        {
            return 0;
        }

        try
        {
            return GetTokenInformation(token, tokenInfoClass, out var value, sizeof(int), out _) ? value : 0;
        }
        finally
        {
            CloseHandle(token);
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
