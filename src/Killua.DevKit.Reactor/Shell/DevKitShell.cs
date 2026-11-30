using Killua.DevKit.Localization;
using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Killua.DevKit.Reactor.Hosting;
using Killua.DevKit.Reactor.Navigation;
using Killua.DevKit.Reactor.Theming;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Reactor.Navigation;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Reactor.Shell;

public sealed class DevKitShell : DevKitComponent
{
    public override Element Render()
    {
        var routes = UseService<RouteTable>();
        var factory = UseService<RouteFactory>();
        var navigation = UseService<INavigationService>();
        var options = UseService<DevKitOptions>();
        var theme = UseService<IThemeService>();
        var localization = UseLocalization();
        UseObservable(theme);

        var startRoute = routes.StartRoute;
        var nav = UseNavigation(startRoute);
        _ = UseMemo(
            () =>
            {
                ((INavigationHost)navigation).SeedInitial(nav, startRoute);
                return true;
            },
            navigation,
            nav);
        UseEffect(() => ((INavigationHost)navigation).Attach(nav), nav);

        var window = UseWindow() ?? ReactorApp.PrimaryWindow;
        UseSystemBackButton(nav, window?.NativeWindow!);

        var (isPaneOpen, setPaneOpen) = UseState(true);

        var menu = BuildMenu(routes.NavItems, localization, footer: false);
        var footer = BuildMenu(routes.NavItems, localization, footer: true);

        var titleText = options.TitleKey is { Length: > 0 } titleKey
            ? localization.GetString(titleKey, options.Title ?? options.AppId)
            : options.Title ?? options.AppId;

        var titleBar = (TitleBar(titleText) with
        {
            SuppressIcon = true,
            PreferredTheme = theme.Mode.ToTitleBarTheme()
        })
            .Tall()
            .RequestedTheme(theme.Mode.ToElementTheme())
            .WithNavigation(nav)
            .PaneToggleButtonVisible(true)
            .PaneToggleRequested(() => setPaneOpen(!isPaneOpen));

        var host = NavigationHost(nav, factory.Create)
            with
            {
                CacheMode = NavigationCacheMode.Enabled,
                CacheSize = 8
            };

        var view = NavigationView(menu, content: host)
            with
            {
                FooterMenuItems = footer,
                IsSettingsVisible = false,
                OnItemInvoked = tag =>
                {
                    if (!string.IsNullOrEmpty(tag) &&
                        !string.Equals(tag, nav.CurrentRoute.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        nav.Navigate(new Route(tag));
                    }
                }
            };

        var shell = view
            .WithNavigation(
                nav,
                route => routes.NavItems
                    .FirstOrDefault(item => string.Equals(item.Route, route.Name, StringComparison.OrdinalIgnoreCase))?.Route!,
                tag => new Route(tag))
            .IsPaneOpen(isPaneOpen, setPaneOpen)
            .BackButtonVisible(false)
            .PaneToggleButtonVisible(false)
            .Flex(grow: 1, basis: 0);

        return FlexColumn(titleBar, shell).Provide(DevKitContexts.Navigation, nav);
    }

    private static NavigationViewItemData[] BuildMenu(
        IReadOnlyList<NavItemDescriptor> items,
        ILocalizationService localization,
        bool footer)
    {
        var result = new List<NavigationViewItemData>();
        string? currentGroup = null;

        foreach (var item in items.Where(item => item.IsFooter == footer))
        {
            if (!footer && item.Group is { Length: > 0 } group && !string.Equals(group, currentGroup, StringComparison.Ordinal))
            {
                var headerText = item.GroupKey is { Length: > 0 } groupKey
                    ? localization.GetString(groupKey, group)
                    : group;
                result.Add(NavItemHeader(headerText));
                currentGroup = group;
            }

            var labelText = item.LabelKey is { Length: > 0 } labelKey
                ? localization.GetString(labelKey, item.Label)
                : item.Label;

            var entry = NavItem(labelText, tag: item.Route);
            if (!string.IsNullOrEmpty(item.IconGlyph))
            {
                entry = entry with { IconElement = new FontIconData(item.IconGlyph) };
            }

            result.Add(entry);
        }

        return [.. result];
    }
}
