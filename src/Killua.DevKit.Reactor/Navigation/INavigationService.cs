using Killua.DevKit.Navigation;

namespace Killua.DevKit.Reactor.Navigation;

public interface INavigationService
{
    Route CurrentRoute { get; }

    bool CanGoBack { get; }

    bool CanGoForward { get; }

    bool Navigate(Route route);

    bool Replace(Route route);

    bool Reset(Route route);

    bool GoBack();

    bool GoForward();
}
