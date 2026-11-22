using Killua.DevKit.Navigation;
using Microsoft.UI.Reactor.Core;

namespace Killua.DevKit.Reactor.Navigation;

/// <summary>Maps a route to its component element. Each generated route catalog contributes one factory.</summary>
public sealed class RouteFactory
{
    private readonly List<Func<Route, Element?>> _factories = [];

    public void Add(Func<Route, Element?> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factories.Add(factory);
    }

    public Element Create(Route route)
    {
        foreach (var factory in _factories)
        {
            if (factory(route) is { } element)
            {
                return element;
            }
        }

        return global::Microsoft.UI.Reactor.Factories.TextBlock($"Route '{route.Name}' is not registered.");
    }
}

