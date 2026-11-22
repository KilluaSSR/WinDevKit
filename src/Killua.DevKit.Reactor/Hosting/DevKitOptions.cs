using Microsoft.Extensions.Logging;
using Killua.DevKit.Reactor.Theming;
using Microsoft.UI.Reactor.Core;

namespace Killua.DevKit.Reactor.Hosting;

/// <summary>Everything the host needs before the Reactor window is created.</summary>
public sealed class DevKitOptions
{
    public required string AppId { get; init; }

    public string? Title { get; init; }

    public double Width { get; init; } = 1200;

    public double Height { get; init; } = 780;

    public double MinWidth { get; init; } = 760;

    public double MinHeight { get; init; } = 520;

    public ThemeMode Theme { get; init; } = ThemeMode.System;

    public BackdropKind Backdrop { get; init; } = BackdropKind.Mica;

    /// <summary>Defaults to <c>%LOCALAPPDATA%\&lt;AppId&gt;</c>.</summary>
    public string? DataDirectory { get; init; }

    /// <summary>Restores and saves the window size/position through Reactor's placement store.</summary>
    public bool PersistWindowPlacement { get; init; } = true;

    public bool HandleUnhandledExceptions { get; init; } = true;

    public bool EnableFileLogging { get; init; } = true;

    public LogLevel MinimumLogLevel { get; init; } = LogLevel.Information;
}

