using System.Globalization;
using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Gallery.Features.Preferences;

[Route("preferences")]
[NavItem("Preferences", LabelKey = "nav.preferences", Group = "System", GroupKey = "nav.group.system", Icon = "\uE713", Order = 40)]
public sealed class PreferencesComponent : DevKitComponent
{
    public override Element Render()
    {
        var viewModel = UseViewModel<PreferencesViewModel>();
        var localization = UseLocalization();
        var state = viewModel.UiState;

        return ScrollView(
            VStack(
                20,
                Grid(
                    columns: [GridSize.Star(), GridSize.Auto],
                    rows: [GridSize.Auto],
                    VStack(
                        6,
                        Title(localization.GetString("pref.title", "Appearance & Persistent Settings")),
                        Body(localization.GetString("pref.subtitle", string.Empty))
                            .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                            .TextWrapping(TextWrapping.WrapWholeWords),
                        Caption($"Backend: {state.StoragePath}  ·  Active Locale: {localization.Locale}")
                            .Foreground(Theme.Ref("TextFillColorSecondaryBrush")))
                        .Grid(column: 0),
                    Button(localization.GetString("pref.reset", "Restore Defaults"), () => viewModel.RestoreDefaultsCommand.Execute(null))
                        .VAlign(VerticalAlignment.Top)
                        .Grid(column: 1)),
                Card(
                    VStack(
                        16,
                        Subtitle(localization.GetString("pref.appearance", "Window Theme, Material & Language")),
                        Grid(
                            columns: [GridSize.Star(), GridSize.Star(), GridSize.Star()],
                            rows: [GridSize.Auto],
                            VStack(
                                4,
                                Body(localization.GetString("pref.theme", "Theme mode")),
                                ComboBox(PreferencesViewModel.ThemeOptions, state.ThemeIndex, viewModel.SetThemeIndex)
                                    .AutomationName(localization.GetString("pref.theme", "Theme mode"))
                                    .HAlign(HorizontalAlignment.Stretch))
                                .Margin(0, 0, 10, 0)
                                .Grid(column: 0),
                            VStack(
                                4,
                                Body(localization.GetString("pref.backdrop", "Backdrop material")),
                                ComboBox(PreferencesViewModel.BackdropOptions, state.BackdropIndex, viewModel.SetBackdropIndex)
                                    .AutomationName(localization.GetString("pref.backdrop", "Backdrop material"))
                                    .HAlign(HorizontalAlignment.Stretch))
                                .Margin(5, 0, 5, 0)
                                .Grid(column: 1),
                            VStack(
                                4,
                                Body(localization.GetString("pref.language", "Display language")),
                                ComboBox(PreferencesViewModel.LanguageOptions, state.LanguageIndex, viewModel.SetLanguageIndex)
                                    .AutomationName(localization.GetString("pref.language", "Display language"))
                                    .HAlign(HorizontalAlignment.Stretch))
                                .Margin(10, 0, 0, 0)
                                .Grid(column: 2)),
                        ToggleSwitch(
                            state.UseSystemAccent,
                            viewModel.SetUseSystemAccent,
                            header: localization.GetString("pref.accent", "Use system accent")))),
                Card(
                    VStack(
                        16,
                        Subtitle(localization.GetString("pref.data", "Application Policies & Quotas")),
                        VStack(
                            6,
                            BodyStrong(string.Create(
                                CultureInfo.InvariantCulture,
                                $"{localization.GetString("pref.pageSize", "Page size")}: {(int)state.PageSize}")),
                            Slider(state.PageSize, 10, 200, viewModel.SetPageSize)
                                .StepFrequency(5)
                                .AutomationName(localization.GetString("pref.pageSize", "Page size"))
                                .Width(420)
                                .HAlign(HorizontalAlignment.Left)),
                        ToggleSwitch(
                            state.TelemetryGateEnabled,
                            viewModel.SetTelemetryGate,
                            header: localization.GetString("pref.telemetryGate", "Enable protected operations gate")))),
                Card(
                    VStack(
                        10,
                        Subtitle(localization.GetString("pref.catalog", "Auto-Generated SettingsCatalog Descriptors")),
                        ForEach(
                            state.Descriptors,
                            static row => Border(
                                VStack(
                                    2,
                                    BodyStrong(row.Summary),
                                    Caption(row.Detail).Foreground(Theme.Ref("TextFillColorSecondaryBrush"))))
                                .Padding(12, 8)
                                .CornerRadius(6)
                                .Background(Theme.Ref("SubtleFillColorSecondaryBrush"))
                                .WithKey(row.Key)))))
            .Padding(28));
    }
}
