using Microsoft.UI.Reactor.Core;

namespace Killua.DevKit.Reactor.Hosting;

public static class DevKitApp
{
    public static void Run<TShell>(DevKitOptions options, Action<DevKitBuilder>? configure = null)
        where TShell : Component, new() =>
        DevKitHost.Run<TShell>(options, configure);
}
