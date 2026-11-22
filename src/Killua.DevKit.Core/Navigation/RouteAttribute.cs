namespace Killua.DevKit.Navigation;

/// <summary>Declares a navigable route for a Reactor component. The route name is used by the generated navigation API.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class RouteAttribute(string route) : Attribute
{
    public string Route { get; } = route;

    /// <summary>True for the route shown when the shell starts.</summary>
    public bool Start { get; init; }

    /// <summary>Keeps the component instance alive across navigations.</summary>
    public bool Cache { get; init; }

    /// <summary>Overrides the generated route constant name. Defaults to the component type name without the <c>Component</c> suffix.</summary>
    public string? Name { get; init; }
}

/// <summary>Declares the navigation argument type accepted by a routed component.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class RouteParameterAttribute(Type parameterType) : Attribute
{
    public Type ParameterType { get; } = parameterType;
}

/// <summary>Declares a shell navigation entry. Requires <see cref="RouteAttribute"/> on the same type.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class NavItemAttribute(string label) : Attribute
{
    public string Label { get; } = label;

    /// <summary>Segoe Fluent glyph, for example <c>"\uE80F"</c>.</summary>
    public string? Icon { get; init; }

    public int Order { get; init; }

    /// <summary>Optional group header the item is placed under.</summary>
    public string? Group { get; init; }

    public bool Footer { get; init; }

    /// <summary>Stable identity for the item. Defaults to the route.</summary>
    public string? Key { get; init; }
}
