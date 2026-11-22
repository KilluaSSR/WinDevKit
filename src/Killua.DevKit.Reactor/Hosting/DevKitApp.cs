using Microsoft.UI.Reactor.Core;

namespace Killua.DevKit.Reactor.Hosting;

/// <summary>Entry point for a Reactor-based DevKit app.</summary>
public static class DevKitApp
{
    public static void Run<TShell>(DevKitOptions options, Action<DevKitBuilder>? configure = null)
        where TShell : Component, new() =>
        DevKitHost.Run<TShell>(options, configure);
}
