using Killua.DevKit.Navigation;
using Microsoft.UI.Reactor.Navigation;

namespace Killua.DevKit.Reactor.Navigation;

internal interface INavigationHost
{
    void Attach(NavigationHandle<Route> handle);
}

internal sealed class NavigationService : INavigationService, INavigationHost
{
    private NavigationHandle<Route>? _handle;

    public Route CurrentRoute => _handle?.CurrentRoute ?? Route.None;

    public bool CanGoBack => _handle?.CanGoBack == true;

    public void Attach(NavigationHandle<Route> handle) => _handle = handle;

    public bool Navigate(Route route) => _handle?.Navigate(route) ?? false;

    public bool GoBack() => _handle?.GoBack() ?? false;
}
