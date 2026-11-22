namespace Killua.DevKit.Navigation;

public sealed record NavItemDescriptor(
    string Route,
    string Label,
    string? IconGlyph = null,
    int Order = 0,
    string? Group = null,
    bool IsFooter = false)
{
    public string ItemKey => Route;
}

public sealed record RouteDescriptor(
    string Name,
    Type ComponentType,
    NavItemDescriptor? NavItem = null,
    bool Cache = false,
    bool IsStart = false);

/// <summary>Route metadata registered by generated catalogs. Element creation lives in the UI layer.</summary>
public sealed class RouteTable
{
    private readonly Dictionary<string, RouteDescriptor> _routes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Type, RouteDescriptor> _byComponentType = new();
    private readonly Lock _gate = new();

    public event EventHandler? Changed;

    public Route StartRoute { get; private set; } = Route.None;

    public IReadOnlyList<NavItemDescriptor> NavItems
    {
        get
        {
            lock (_gate)
            {
                return [.. _routes.Values
                    .Where(static route => route.NavItem is not null)
                    .Select(static route => route.NavItem!)
                    .OrderBy(static item => item.Order)
                    .ThenBy(static item => item.Label, StringComparer.CurrentCulture)];
            }
        }
    }

    public IReadOnlyList<RouteDescriptor> Routes
    {
        get
        {
            lock (_gate)
            {
                return [.. _routes.Values];
            }
        }
    }

    public void Add(RouteDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentException.ThrowIfNullOrWhiteSpace(descriptor.Name);

        lock (_gate)
        {
            if (_routes.TryGetValue(descriptor.Name, out var existing))
            {
                throw new InvalidOperationException(
                    $"Route '{descriptor.Name}' is already mapped to '{existing.ComponentType.FullName}'. " +
                    $"Cannot map it to '{descriptor.ComponentType.FullName}'.");
            }

            _routes.Add(descriptor.Name, descriptor);
            _byComponentType[descriptor.ComponentType] = descriptor;

            if (descriptor.IsStart || StartRoute == Route.None)
            {
                StartRoute = new Route(descriptor.Name);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool TryGet(string routeName, out RouteDescriptor descriptor)
    {
        lock (_gate)
        {
            return _routes.TryGetValue(routeName, out descriptor!);
        }
    }

    public RouteDescriptor GetRequired(string routeName) =>
        TryGet(routeName, out var descriptor)
            ? descriptor
            : throw new KeyNotFoundException($"No route named '{routeName}' is registered.");

    public bool TryGetByComponentType(Type componentType, out RouteDescriptor descriptor)
    {
        lock (_gate)
        {
            return _byComponentType.TryGetValue(componentType, out descriptor!);
        }
    }

    /// <summary>Resolves a shell tag to a route. Unknown or null tags fall back to the start route.</summary>
    public Route RouteForTag(string? tag) =>
        string.IsNullOrEmpty(tag) ? StartRoute : new Route(tag);
}
