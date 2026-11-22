using Killua.DevKit.Navigation;
using Microsoft.UI.Reactor.Navigation;

namespace Killua.DevKit.Reactor.Navigation;

/// <summary>Navigation surface for business code. Components can also use Reactor's <c>UseNavigation</c> hooks directly.</summary>
public interface INavigationService
{
    Route CurrentRoute { get; }

    bool CanGoBack { get; }

    bool Navigate(Route route);

    bool GoBack();
}
