namespace Killua.DevKit.Navigation;

/// <summary>
/// Identity of a navigable destination. The argument travels with the route so typed payloads stay attached to the page
/// they were opened for.
/// </summary>
public readonly record struct Route(string Name, object? Argument = null)
{
    public static Route None => new(string.Empty);
}

/// <summary>Optional lifecycle contract for view models or page-scoped objects resolved by DevKit navigation.</summary>
public interface INavigationAware
{
    void OnNavigatedTo(object? parameter);

    void OnNavigatedFrom();
}
