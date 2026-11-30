using Killua.DevKit.Localization;
using Killua.DevKit.Reactor.Components;
using Killua.DevKit.Reactor.Theming;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Reactor.Localization;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Reactor.Hosting;

public sealed class DevKitRoot<TShell> : DevKitComponent
    where TShell : Component, new()
{
    public override Element Render()
    {
        var provider = UseServices();
        var theme = UseService<IThemeService>();
        var localization = UseLocalization();
        var resourceProvider = UseService<IStringResourceProvider>();
        var options = UseService<DevKitOptions>();
        var window = UseWindow();

        UseObservable(theme);

        var resolvedTitle = options.TitleKey is { Length: > 0 } titleKey
            ? localization.GetString(titleKey, options.Title ?? options.AppId)
            : options.Title ?? options.AppId;

        UseEffect(
            () =>
            {
                if (window?.AppWindow is { } appWindow)
                {
                    appWindow.Title = resolvedTitle;
                }
            },
            window,
            resolvedTitle);

        return LocaleProvider(
                localization.Locale,
                Component<TShell>(),
                resourceProvider,
                localization.DefaultLocale)
            .Provide(DevKitContexts.Services, provider)
            .RequestedTheme(theme.Mode.ToElementTheme())
            .Backdrop(theme.Backdrop);
    }
}
