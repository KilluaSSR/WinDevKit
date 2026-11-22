using Microsoft.Extensions.Logging;

namespace Killua.DevKit.Reactor.Diagnostics;

internal static partial class DevKitLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Starting {AppId} {Version} (packaged: {Packaged}, data: {DataDirectory}, routes: {RouteCount}, nav items: {NavItemCount})")]
    public static partial void Starting(
        ILogger logger,
        string appId,
        Version version,
        bool packaged,
        string dataDirectory,
        int routeCount,
        int navItemCount);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Stopping {AppId}")]
    public static partial void Stopping(ILogger logger, string appId);
}

