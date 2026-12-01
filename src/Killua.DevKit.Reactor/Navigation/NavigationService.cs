using Killua.DevKit.Navigation;
using Microsoft.UI.Reactor.Navigation;

namespace Killua.DevKit.Reactor.Navigation;

internal interface INavigationHost
{
    void SeedInitial(NavigationHandle<Route> handle, Route startRoute);

    void Attach(NavigationHandle<Route> handle);
}

internal sealed class NavigationService : INavigationService, INavigationHost
{
    private readonly Lock _gate = new();
    private NavigationHandle<Route>? _handle;
    private Route? _pendingRoute;
    private PendingOperation _pendingOperation;

    private enum PendingOperation
    {
        Navigate,
        Replace,
        Reset
    }

    public Route CurrentRoute
    {
        get
        {
            lock (_gate)
            {
                return _handle?.CurrentRoute ?? _pendingRoute ?? Route.None;
            }
        }
    }

    public bool CanGoBack
    {
        get
        {
            lock (_gate)
            {
                return _handle?.CanGoBack == true;
            }
        }
    }

    public bool CanGoForward
    {
        get
        {
            lock (_gate)
            {
                return _handle?.CanGoForward == true;
            }
        }
    }

    public void SeedInitial(NavigationHandle<Route> handle, Route startRoute)
    {
        Route? pending;
        PendingOperation operation;

        lock (_gate)
        {
            pending = _pendingRoute;
            operation = _pendingOperation;
            _pendingRoute = null;
        }

        if (pending is not { } route || string.IsNullOrWhiteSpace(route.Name))
        {
            return;
        }

        if (operation == PendingOperation.Navigate &&
            !string.IsNullOrWhiteSpace(startRoute.Name) &&
            !string.Equals(route.Name, startRoute.Name, StringComparison.OrdinalIgnoreCase))
        {
            handle.SetState(new NavigationState<Route>(new[] { startRoute }, route, Array.Empty<Route>()));
            return;
        }

        handle.SetState(new NavigationState<Route>(Array.Empty<Route>(), route, Array.Empty<Route>()));
    }

    public void Attach(NavigationHandle<Route> handle)
    {
        Route? pending;
        PendingOperation operation;

        lock (_gate)
        {
            _handle = handle;
            pending = _pendingRoute;
            operation = _pendingOperation;
            _pendingRoute = null;
        }

        if (pending is not { } route || string.IsNullOrWhiteSpace(route.Name))
        {
            return;
        }

        switch (operation)
        {
            case PendingOperation.Replace:
                handle.Replace(route);
                break;
            case PendingOperation.Reset:
                handle.Reset(route);
                break;
            default:
                if (!EqualityComparer<Route>.Default.Equals(handle.CurrentRoute, route))
                {
                    handle.Navigate(route);
                }

                break;
        }
    }

    public bool Navigate(Route route) => EnqueueOrDispatch(route, PendingOperation.Navigate, static (h, r) => h.Navigate(r));

    public bool Replace(Route route) => EnqueueOrDispatch(route, PendingOperation.Replace, static (h, r) => h.Replace(r));

    public bool Reset(Route route) => EnqueueOrDispatch(route, PendingOperation.Reset, static (h, r) => h.Reset(r));

    public bool GoBack()
    {
        NavigationHandle<Route>? handle;
        lock (_gate)
        {
            handle = _handle;
        }

        return handle?.GoBack() ?? false;
    }

    public bool GoForward()
    {
        NavigationHandle<Route>? handle;
        lock (_gate)
        {
            handle = _handle;
        }

        return handle?.GoForward() ?? false;
    }

    private bool EnqueueOrDispatch(
        Route route,
        PendingOperation operation,
        Func<NavigationHandle<Route>, Route, bool> dispatch)
    {
        NavigationHandle<Route>? handle;
        lock (_gate)
        {
            handle = _handle;
            if (handle is null)
            {
                _pendingRoute = route;
                _pendingOperation = operation;
                return true;
            }
        }

        return dispatch(handle, route);
    }
}
