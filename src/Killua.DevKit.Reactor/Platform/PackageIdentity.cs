using System.Runtime.InteropServices;

namespace Killua.DevKit.Reactor.Platform;

internal static partial class PackageIdentity
{
    private const int ErrorInsufficientBuffer = 122;
    private const int AppModelErrorNoPackage = 15700;

    /// <summary>True when the current process has MSIX package identity.</summary>
    public static bool IsPackaged
    {
        get
        {
            var length = 0;
            var result = GetCurrentPackageFullName(ref length, IntPtr.Zero);
            return result is 0 or ErrorInsufficientBuffer && result != AppModelErrorNoPackage;
        }
    }

    [LibraryImport("kernel32.dll")]
    private static partial int GetCurrentPackageFullName(ref int packageFullNameLength, IntPtr packageFullName);
}

