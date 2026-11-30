using Microsoft.Extensions.Logging;

namespace Killua.DevKit.Reactor.Diagnostics;

internal static partial class DevKitLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Starting {AppId} {Version} (packaged: {Packaged}, locale: {Locale}, data: {DataDirectory}, routes: {RouteCount}, nav items: {NavItemCount})")]
    public static partial void Starting(
        ILogger logger,
        string appId,
        Version version,
        bool packaged,
        string locale,
        string dataDirectory,
        int routeCount,
        int navItemCount);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Stopping {AppId}")]
    public static partial void Stopping(ILogger logger, string appId);

    [LoggerMessage(EventId = 3, Level = LogLevel.Error, Message = "Lifecycle handler {Handler} failed during {Stage}")]
    public static partial void LifecycleHandlerFailed(ILogger logger, Exception exception, string handler, string stage);

    [LoggerMessage(EventId = 4, Level = LogLevel.Critical, Message = "{Message}")]
    public static partial void UnhandledException(ILogger logger, Exception? exception, string message);
}
