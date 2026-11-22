using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Killua.DevKit.Reactor.Hosting;
using Killua.DevKit.Reactor.Navigation;
using Killua.DevKit.Reactor.Theming;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Reactor.Navigation;
using Microsoft.UI.Xaml.Controls;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Reactor.Shell;

/// <summary>
/// NavigationView shell assembled from generated route metadata. The title bar, back button and pane state are all
/// declarative Reactor elements; no XAML or code-behind participates.
/// </summary>
public sealed class DevKitShell : DevKitComponent
{
    public override Element Render()
    {
        var routes = UseService<RouteTable>();
        var factory = UseService<RouteFactory>();
        var navigation = UseService<INavigationService>();
        var options = UseService<DevKitOptions>();
        var theme = UseService<IThemeService>();
        UseObservable(theme);

        var nav = UseNavigation(routes.StartRoute);
        UseEffect(() => ((INavigationHost)navigation).Attach(nav), nav);
        UseSystemBackButton(nav, ReactorApp.PrimaryWindow!.NativeWindow);

        var (isPaneOpen, setPaneOpen) = UseState(true);

        var menu = BuildMenu(routes.NavItems, footer: false);
        var footer = BuildMenu(routes.NavItems, footer: true);

        var elementTheme = theme.Mode switch
        {
            ThemeMode.Light => Microsoft.UI.Xaml.ElementTheme.Light,
            ThemeMode.Dark => Microsoft.UI.Xaml.ElementTheme.Dark,
            _ => Microsoft.UI.Xaml.ElementTheme.Default
        };

        var titleBarTheme = theme.Mode switch
        {
            ThemeMode.Light => WindowTitleBarTheme.Light,
            ThemeMode.Dark => WindowTitleBarTheme.Dark,
            _ => WindowTitleBarTheme.UseDefaultAppMode
        };

        var titleBar = (TitleBar(options.Title ?? options.AppId) with
        {
            SuppressIcon = true,
            PreferredTheme = titleBarTheme
        })
            .RequestedTheme(elementTheme)
            .WithNavigation(nav)
            .PaneToggleButtonVisible(true)
            .PaneToggleRequested(() => setPaneOpen(!isPaneOpen));

        var host = NavigationHost(nav, factory.Create)
            with
            {
                CacheMode = NavigationCacheMode.Enabled,
                CacheSize = 8
            };

        var currentName = nav.CurrentRoute.Name;
        var selectedTag = routes.NavItems
            .FirstOrDefault(item => string.Equals(item.Route, currentName, StringComparison.Ordinal))?.Route
            ?? (routes.NavItems.Count > 0 ? routes.NavItems[0].Route : string.Empty);

        var view = NavigationView(menu, content: host)
            with
            {
                FooterMenuItems = footer,
                IsSettingsVisible = false,
                SelectedTag = selectedTag,
                OnSelectedTagChanged = tag =>
                {
                    if (!string.IsNullOrEmpty(tag))
                    {
                        nav.Navigate(new Route(tag));
                    }
                }
            };

        var shell = view
            .IsPaneOpen(isPaneOpen, setPaneOpen)
            .BackButtonVisible(false)
            .PaneToggleButtonVisible(false)
            .Flex(grow: 1, basis: 0);

        return FlexColumn(titleBar, shell);
    }

    private static NavigationViewItemData[] BuildMenu(IReadOnlyList<NavItemDescriptor> items, bool footer)
    {
        var result = new List<NavigationViewItemData>();
        string? currentGroup = null;

        foreach (var item in items.Where(item => item.IsFooter == footer))
        {
            if (!footer && item.Group is { Length: > 0 } group && !string.Equals(group, currentGroup, StringComparison.Ordinal))
            {
                result.Add(NavItemHeader(group));
                currentGroup = group;
            }

            var entry = NavItem(item.Label, tag: item.Route);
            if (!string.IsNullOrEmpty(item.IconGlyph))
            {
                entry = entry with { IconElement = new FontIconData(item.IconGlyph) };
            }

            result.Add(entry);
        }

        return [.. result];
    }
}
