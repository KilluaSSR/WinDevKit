using Killua.DevKit.Reactor.Theming;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Reactor.Core;

namespace Killua.DevKit.Reactor.Hosting;

public sealed class DevKitOptions
{
    public required string AppId { get; init; }

    public string? Title { get; init; }

    public string? TitleKey { get; init; }

    public double Width { get; init; } = 1200;

    public double Height { get; init; } = 780;

    public double MinWidth { get; init; } = 760;

    public double MinHeight { get; init; } = 520;

    public ThemeMode Theme { get; init; } = ThemeMode.System;

    public BackdropKind Backdrop { get; init; } = BackdropKind.Mica;

    public string DefaultLocale { get; init; } = "en-US";

    public string? Locale { get; init; }

    public string? StringsDirectory { get; init; }

    public string? DataDirectory { get; init; }

    public bool PersistWindowPlacement { get; init; } = true;

    public bool SingleInstance { get; init; }

    public string? SingleInstanceKey { get; init; }

    public bool HandleUnhandledExceptions { get; init; } = true;

    public bool RecoverFromUnhandledUiExceptions { get; init; }

    public bool EnableFileLogging { get; init; } = true;

    public LogLevel MinimumLogLevel { get; init; } = LogLevel.Information;
}
