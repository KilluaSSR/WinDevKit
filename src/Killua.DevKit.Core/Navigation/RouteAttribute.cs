namespace Killua.DevKit.Navigation;

[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class RouteAttribute(string route) : Attribute
{
    public string Route { get; } = route;

    public bool Start { get; init; }

    public bool Cache { get; init; }

    public string? Name { get; init; }
}

[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class RouteParameterAttribute(Type parameterType) : Attribute
{
    public Type ParameterType { get; } = parameterType;
}

[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class NavItemAttribute(string label) : Attribute
{
    public string Label { get; } = label;

    public string? Icon { get; init; }

    public int Order { get; init; }

    public string? Group { get; init; }

    public bool Footer { get; init; }

    public string? Key { get; init; }

    public string? LabelKey { get; init; }

    public string? GroupKey { get; init; }
}
