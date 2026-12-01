using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Killua.DevKit.Modules;
using Microsoft.Extensions.Logging;

namespace Killua.DevKit.Shell;

/// <summary>
/// Provides common Windows Shell notifications, Explorer reload, DNS cache flush, and shell-open operations.
/// </summary>
public interface IWindowsShellService
{
    /// <summary>Broadcasts <c>WM_SETTINGCHANGE</c> and <c>SHCNE_ASSOCCHANGED</c> to top-level windows and Windows Shell.</summary>
    void BroadcastSettingChange();

    /// <summary>Gracefully restarts <c>explorer.exe</c> without signing out the user session.</summary>
    Task<bool> RestartExplorerAsync(CancellationToken cancellationToken = default);

    /// <summary>Flushes the local Windows DNS resolver cache.</summary>
    Task<(bool Succeeded, string Output)> FlushDnsCacheAsync(CancellationToken cancellationToken = default);

    /// <summary>Opens a file path or URI using the default Windows Shell handler.</summary>
    bool TryOpen(string pathOrUri);
}

/// <summary>
/// Default DI service wrapping <see cref="WindowsShell"/> operations with structured logging.
/// </summary>
[DevKitService(ServiceType = typeof(IWindowsShellService))]
public sealed partial class WindowsShellService(ILogger<WindowsShellService> logger) : IWindowsShellService
{
    public void BroadcastSettingChange() => WindowsShell.BroadcastSettingChange();

    public async Task<bool> RestartExplorerAsync(CancellationToken cancellationToken = default)
    {
        var ok = await WindowsShell.RestartExplorerAsync(cancellationToken).ConfigureAwait(false);
        if (ok)
        {
            LogExplorerRestarted(logger);
        }
        else
        {
            LogExplorerRestartWarning(logger);
        }

        return ok;
    }

    public async Task<(bool Succeeded, string Output)> FlushDnsCacheAsync(CancellationToken cancellationToken = default)
    {
        var result = await WindowsShell.FlushDnsCacheAsync(cancellationToken).ConfigureAwait(false);
        LogDnsFlushed(logger, result.Succeeded);
        return result;
    }

    public bool TryOpen(string pathOrUri) => WindowsShell.TryOpen(pathOrUri);

    [LoggerMessage(Level = LogLevel.Information, Message = "Restarted Windows Explorer.")]
    private static partial void LogExplorerRestarted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Windows Explorer restart did not complete cleanly.")]
    private static partial void LogExplorerRestartWarning(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "DNS resolver cache flush completed (Succeeded={Succeeded})")]
    private static partial void LogDnsFlushed(ILogger logger, bool succeeded);
}

/// <summary>
/// Static Win32 / Shell helpers for broadcasting system setting changes, restarting Explorer, and running hidden system commands.
/// </summary>
public static partial class WindowsShell
{
    private static readonly IntPtr s_hwndBroadcast = new(0xFFFF);
    private const uint WmSettingChange = 0x001A;
    private const uint SmtoAbortIfHung = 0x0002;
    private const int ShcneAssocChanged = 0x08000000;
    private const uint ShcnfIdList = 0x0000;

    /// <summary>
    /// Broadcasts policy, theme, environment, and shell association refresh notifications to running windows.
    /// </summary>
    public static void BroadcastSettingChange()
    {
        _ = SendMessageTimeout(s_hwndBroadcast, WmSettingChange, 0, "ImmersiveColorSet", SmtoAbortIfHung, 120, out _);
        _ = SendMessageTimeout(s_hwndBroadcast, WmSettingChange, 0, "Policy", SmtoAbortIfHung, 120, out _);
        _ = SendMessageTimeout(s_hwndBroadcast, WmSettingChange, 0, "TraySettings", SmtoAbortIfHung, 120, out _);
        _ = SendMessageTimeout(s_hwndBroadcast, WmSettingChange, 0, "Environment", SmtoAbortIfHung, 120, out _);
        SHChangeNotify(ShcneAssocChanged, ShcnfIdList, IntPtr.Zero, IntPtr.Zero);
    }

    /// <summary>
    /// Terminates running <c>explorer.exe</c> shell instances and relaunches the desktop shell cleanly.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    public static async Task<bool> RestartExplorerAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            foreach (var proc in Process.GetProcessesByName("explorer"))
            {
                using (proc)
                {
                    try
                    {
                        proc.Kill();
                        await proc.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            await Task.Delay(250, cancellationToken).ConfigureAwait(false);

            if (Process.GetProcessesByName("explorer").Length == 0)
            {
                var explorerExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                using var started = Process.Start(new ProcessStartInfo(explorerExe) { UseShellExecute = true });
            }

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Flushes the Windows DNS resolver cache via <c>ipconfig /flushdns</c>.
    /// </summary>
    public static async Task<(bool Succeeded, string Output)> FlushDnsCacheAsync(CancellationToken cancellationToken = default)
    {
        var (code, output) = await RunProcessCaptureAsync("ipconfig.exe", "/flushdns", cancellationToken).ConfigureAwait(false);
        return (code == 0, output.Trim());
    }

    /// <summary>
    /// Opens a file path or URL via <c>ShellExecute</c> without throwing on missing handlers.
    /// </summary>
    public static bool TryOpen(string pathOrUri)
    {
        if (string.IsNullOrWhiteSpace(pathOrUri))
        {
            return false;
        }

        try
        {
            using var proc = Process.Start(new ProcessStartInfo(pathOrUri) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            return false;
        }
    }

    /// <summary>
    /// Runs a windowless command-line process and captures its combined standard output/error text.
    /// </summary>
    public static async Task<(int ExitCode, string Output)> RunProcessCaptureAsync(
        string fileName,
        string arguments,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        process.Start();
        var stdOutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stdErrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await Task.WhenAll(stdOutTask, stdErrTask, process.WaitForExitAsync(cancellationToken)).ConfigureAwait(false);

        var stdOut = await stdOutTask.ConfigureAwait(false);
        var stdErr = await stdErrTask.ConfigureAwait(false);
        return (process.ExitCode, string.IsNullOrWhiteSpace(stdOut) ? stdErr : stdOut);
    }

    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial IntPtr SendMessageTimeout(
        IntPtr hWnd,
        uint msg,
        nuint wParam,
        string? lParam,
        uint fuFlags,
        uint uTimeout,
        out nuint lpdwResult);

    [LibraryImport("shell32.dll")]
    private static partial void SHChangeNotify(
        int wEventId,
        uint uFlags,
        IntPtr dwItem1,
        IntPtr dwItem2);
}
