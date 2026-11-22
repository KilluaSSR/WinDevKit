using Killua.DevKit.Reactor.Components;
using Killua.DevKit.Reactor.Theming;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Reactor.Hosting;

/// <summary>
/// Root component: applies the current theme and backdrop around the application shell and re-renders when the theme
/// changes.
/// </summary>
public sealed class DevKitRoot<TShell> : DevKitComponent
    where TShell : Component, new()
{
    public override Element Render()
    {
        var theme = UseService<IThemeService>();
        UseObservable(theme);

        var elementTheme = theme.Mode switch
        {
            ThemeMode.Light => ElementTheme.Light,
            ThemeMode.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };

        return Component<TShell>()
            .RequestedTheme(elementTheme)
            .Backdrop(theme.Backdrop);
    }
}

