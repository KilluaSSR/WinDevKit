using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Killua.DevKit.Reactor.Theming;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Gallery.Features.Home;

[Route("home", Start = true)]
[NavItem("Overview", LabelKey = "nav.home", Group = "Overview", GroupKey = "nav.group.overview", Icon = "\uE80F", Order = 0)]
public sealed class HomeComponent : DevKitComponent
{
    public override Element Render()
    {
        var viewModel = UseViewModel<HomeViewModel>();
        var localization = UseLocalization();
        var theme = UseService<IThemeService>();
        var lifecycle = UseAppLifecycle();
        UseObservable(theme);
        var state = viewModel.UiState;

        return ScrollView(
            VStack(
                20,
                Card(
                    VStack(
                        14,
                        Grid(
                            columns: [GridSize.Star(), GridSize.Auto],
                            rows: [GridSize.Auto],
                            VStack(
                                4,
                                Title(localization.GetString("home.title", "Killua DevKit Workbench")),
                                Caption($"{state.EnvironmentBadge}  ·  Locale={localization.Locale}  ·  Theme={theme.Mode}  ·  Backdrop={theme.Backdrop}  ·  WindowActive={lifecycle.IsWindowActive}")
                                    .Foreground(Theme.Ref("TextFillColorSecondaryBrush")))
                                .Grid(column: 0),
                            HStack(
                                8,
                                Button(localization.GetString("home.switchLocale", "Switch Language"), () => viewModel.ToggleLanguageCommand.Execute(null))
                                    .AccentButton(),
                                Button($"{localization.GetString("home.cycleTheme", "Cycle Theme")} ({theme.Mode})", () => viewModel.CycleThemeCommand.Execute(null)),
                                Button($"{localization.GetString("home.cycleBackdrop", "Cycle Backdrop")} ({theme.Backdrop})", () => viewModel.CycleBackdropCommand.Execute(null)))
                                .VAlign(VerticalAlignment.Top)
                                .Grid(column: 1)),
                        Body(localization.GetString("home.subtitle", string.Empty))
                            .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                            .TextWrapping(TextWrapping.WrapWholeWords))),
                Grid(
                    columns: [GridSize.Star(), GridSize.Star(), GridSize.Star(), GridSize.Star()],
                    rows: [GridSize.Auto],
                    KpiCard(localization.GetString("home.kpi.network", "Network"), state.NetworkHeadline, state.NetworkDetail).Margin(0, 0, 8, 0).Grid(column: 0),
                    KpiCard(localization.GetString("home.kpi.security", "Security"), state.SecurityHeadline, state.SecurityDetail).Margin(4, 0, 4, 0).Grid(column: 1),
                    KpiCard(localization.GetString("home.kpi.catalogs", "Catalogs"), state.CatalogHeadline, state.CatalogDetail).Margin(4, 0, 4, 0).Grid(column: 2),
                    KpiCard(localization.GetString("home.kpi.logs", "Logs"), state.LogHeadline, state.LogDetail).Margin(8, 0, 0, 0).Grid(column: 3)),
                Card(
                    VStack(
                        14,
                        Subtitle(localization.GetString("home.launcher.title", "Typed Route Launcher")),
                        Body(localization.GetString("home.launcher.desc", string.Empty))
                            .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                            .TextWrapping(TextWrapping.WrapWholeWords),
                        Grid(
                            columns: [GridSize.Star(2), GridSize.Star(1), GridSize.Auto],
                            rows: [GridSize.Auto],
                            TextBox(
                                state.CustomPayload,
                                viewModel.SetCustomPayload,
                                header: localization.GetString("home.launcher.payload", "Payload message"))
                                .Margin(0, 0, 12, 0)
                                .Grid(column: 0),
                            VStack(
                                4,
                                Body(localization.GetString("home.launcher.scenario", "Scenario preset")),
                                ComboBox(HomeViewModel.Scenarios, state.ScenarioIndex, viewModel.SetScenarioIndex)
                                    .AutomationName(localization.GetString("home.launcher.scenario", "Scenario preset"))
                                    .HAlign(HorizontalAlignment.Stretch))
                                .Margin(0, 0, 12, 0)
                                .Grid(column: 1),
                            Button(localization.GetString("home.launcher.open", "Open Playground"), () => viewModel.LaunchPlaygroundCommand.Execute(null))
                                .AccentButton()
                                .VAlign(VerticalAlignment.Bottom)
                                .Grid(column: 2)))),
                Card(
                    VStack(
                        12,
                        Subtitle(localization.GetString("home.shortcuts.title", "Interactive Capability Labs")),
                        HStack(
                            12,
                            Button(localization.GetString("home.shortcuts.stateLab", "State & Guards Lab"), () => viewModel.OpenStateLabCommand.Execute(null)),
                            Button(localization.GetString("home.shortcuts.platform", "Platform Studio"), () => viewModel.OpenPlatformCommand.Execute(null)),
                            Button(localization.GetString("home.shortcuts.diagnostics", "Live Logs"), () => viewModel.OpenDiagnosticsCommand.Execute(null)),
                            Button(localization.GetString("home.shortcuts.preferences", "Theme & Backdrop"), () => viewModel.OpenPreferencesCommand.Execute(null))))))
            .Padding(28));
    }

    private static BorderElement KpiCard(string label, string headline, string detail) =>
        Card(
            VStack(
                6,
                Caption(label).Foreground(Theme.Ref("TextFillColorSecondaryBrush")),
                Subtitle(headline),
                Caption(detail)
                    .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                    .TextTrimming(TextTrimming.CharacterEllipsis)
                    .ToolTip(detail)));
}
