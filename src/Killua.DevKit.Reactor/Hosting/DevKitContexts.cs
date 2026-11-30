using Killua.DevKit.Navigation;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Reactor.Navigation;

namespace Killua.DevKit.Reactor.Hosting;

public static class DevKitContexts
{
    public static Context<IServiceProvider?> Services { get; } = new(null, "Killua.DevKit.Services");

    public static Context<NavigationHandle<Route>?> Navigation { get; } = new(null, "Killua.DevKit.Navigation");
}
