using System.Runtime.InteropServices;

namespace Killua.DevKit.Reactor.Platform;

internal static partial class PackageIdentity
{
    private const int ErrorInsufficientBuffer = 122;

    public static bool IsPackaged
    {
        get
        {
            var length = 0;
            var result = GetCurrentPackageFullName(ref length, IntPtr.Zero);
            return result is 0 or ErrorInsufficientBuffer;
        }
    }

    [LibraryImport("kernel32.dll")]
    private static partial int GetCurrentPackageFullName(ref int packageFullNameLength, IntPtr packageFullName);
}
