using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Killua.DevKit.Lifecycle;
using Microsoft.UI.Reactor;
using Microsoft.Windows.AppLifecycle;
using Windows.ApplicationModel.Activation;
using WinRT.Interop;

namespace Killua.DevKit.Reactor.Lifecycle;

internal sealed partial class WindowsAppLifecycleCoordinator : IDisposable
{
    private const int SwRestore = 9;

    private AppInstance? _registeredInstance;
    private Action<AppActivation>? _onRedirectedActivation;
    private bool _disposed;

    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    public bool TryInitializeSingleInstance(string key, out AppActivation initialActivation)
    {
        initialActivation = CaptureCurrentActivation(isRedirected: false);

        try
        {
            var main = AppInstance.FindOrRegisterForKey(key);
            if (!main.IsCurrent)
            {
                var currentArgs = AppInstance.GetCurrent().GetActivatedEventArgs();
                Task.Run(() => main.RedirectActivationToAsync(currentArgs).AsTask()).GetAwaiter().GetResult();
                return false;
            }

            _registeredInstance = main;
            main.Activated += OnInstanceActivated;
            return true;
        }
        catch (Exception)
        {
            return true;
        }
    }

    public void OnRedirected(Action<AppActivation> handler) =>
        _onRedirectedActivation = handler;

    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    public static AppActivation CaptureCurrentActivation(bool isRedirected)
    {
        try
        {
            var args = AppInstance.GetCurrent().GetActivatedEventArgs();
            return MapActivation(args, isRedirected);
        }
        catch (Exception)
        {
            return AppActivation.FromCommandLine(isRedirected: isRedirected);
        }
    }

    public static AppActivation MergeLaunchActivation(AppActivation current, LaunchActivation launch)
    {
        if (current.Kind != AppActivationKind.Launch)
        {
            return current;
        }

        return launch.Kind switch
        {
            LaunchKind.Protocol when Uri.TryCreate(launch.Arguments, UriKind.Absolute, out var uri) =>
                current with { Kind = AppActivationKind.Protocol, Arguments = launch.Arguments ?? string.Empty, ProtocolUri = uri },
            LaunchKind.File when launch.Files.Count > 0 =>
                current with { Kind = AppActivationKind.File, Arguments = launch.Arguments ?? string.Empty, Files = launch.Files },
            LaunchKind.Toast =>
                current with { Kind = AppActivationKind.Notification, Arguments = launch.Arguments ?? string.Empty },
            _ when !string.IsNullOrEmpty(launch.Arguments) && string.IsNullOrEmpty(current.Arguments) =>
                current with { Arguments = launch.Arguments },
            _ => current
        };
    }

    public static void BringPrimaryWindowToForeground()
    {
        if (ReactorApp.PrimaryWindow is not { } window)
        {
            return;
        }

        try
        {
            var hwnd = WindowNative.GetWindowHandle(window.NativeWindow);
            if (hwnd != IntPtr.Zero)
            {
                if (IsIconic(hwnd))
                {
                    _ = ShowWindow(hwnd, SwRestore);
                }

                _ = SetForegroundWindow(hwnd);
            }

            window.Activate();
        }
        catch (COMException)
        {
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_registeredInstance is not null)
        {
            _registeredInstance.Activated -= OnInstanceActivated;
            _registeredInstance = null;
        }
    }

    private void OnInstanceActivated(object? sender, AppActivationArguments args)
    {
        var activation = MapActivation(args, isRedirected: true);
        if (ReactorApp.UIDispatcher is { } dispatcher)
        {
            dispatcher.TryEnqueue(() =>
            {
                BringPrimaryWindowToForeground();
                _onRedirectedActivation?.Invoke(activation);
            });
            return;
        }

        _onRedirectedActivation?.Invoke(activation);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    private static AppActivation MapActivation(AppActivationArguments args, bool isRedirected)
    {
        var commandLine = isRedirected ? Array.Empty<string>() : Environment.GetCommandLineArgs();

        try
        {
            switch (args.Kind)
            {
                case ExtendedActivationKind.Protocol when args.Data is IProtocolActivatedEventArgs protocol:
                    return new AppActivation(
                        AppActivationKind.Protocol,
                        protocol.Uri?.ToString() ?? string.Empty,
                        commandLine,
                        protocol.Uri,
                        [],
                        isRedirected,
                        DateTimeOffset.Now);

                case ExtendedActivationKind.File when args.Data is IFileActivatedEventArgs file:
                    var paths = file.Files
                        .Select(static item => item.Path)
                        .Where(static path => !string.IsNullOrWhiteSpace(path))
                        .ToArray();
                    return new AppActivation(
                        AppActivationKind.File,
                        string.Join(' ', paths),
                        commandLine,
                        null,
                        paths,
                        isRedirected,
                        DateTimeOffset.Now);

                case ExtendedActivationKind.StartupTask:
                    return new AppActivation(
                        AppActivationKind.StartupTask,
                        string.Empty,
                        commandLine,
                        null,
                        [],
                        isRedirected,
                        DateTimeOffset.Now);

                case ExtendedActivationKind.AppNotification:
                    return new AppActivation(
                        AppActivationKind.Notification,
                        string.Empty,
                        commandLine,
                        null,
                        [],
                        isRedirected,
                        DateTimeOffset.Now);

                case ExtendedActivationKind.Launch when args.Data is ILaunchActivatedEventArgs launch && !string.IsNullOrWhiteSpace(launch.Arguments):
                    if (!isRedirected)
                    {
                        var fromCmd = AppActivation.FromCommandLine(commandLine, isRedirected: false);
                        if (fromCmd.Kind != AppActivationKind.Launch)
                        {
                            return fromCmd;
                        }
                    }

                    return AppActivation.FromArgumentString(launch.Arguments, isRedirected);
            }
        }
        catch (Exception)
        {
        }

        return isRedirected
            ? new AppActivation(AppActivationKind.Launch, string.Empty, [], null, [], true, DateTimeOffset.Now)
            : AppActivation.FromCommandLine(commandLine, isRedirected: false);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(IntPtr hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(IntPtr hWnd);
}
