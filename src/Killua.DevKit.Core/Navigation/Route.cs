namespace Killua.DevKit.Navigation;

public readonly record struct Route
{
    private readonly string? _name;

    public Route(string name, object? argument = null)
    {
        _name = name ?? string.Empty;
        Argument = argument;
    }

    public string Name => _name ?? string.Empty;

    public object? Argument { get; init; }

    public static Route None => new(string.Empty);

    public bool Equals(Route other) =>
        StringComparer.OrdinalIgnoreCase.Equals(Name, other.Name) &&
        EqualityComparer<object?>.Default.Equals(Argument, other.Argument);

    public override int GetHashCode() =>
        HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(Name), Argument);
}

public interface INavigationAware
{
    void OnNavigatedTo(object? parameter);

    void OnNavigatedFrom();
}
