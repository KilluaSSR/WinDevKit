using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Gallery.Features.Platform;

[Route("platform")]
[NavItem("Platform Studio", LabelKey = "nav.platform", Group = "Capabilities", GroupKey = "nav.group.capabilities", Icon = "\uE7F8", Order = 20)]
public sealed class PlatformComponent : DevKitComponent
{
    public override Element Render()
    {
        var viewModel = UseViewModel<PlatformViewModel>();
        var localization = UseLocalization();
        var lifecycle = UseAppLifecycle();
        var state = viewModel.UiState;

        return ScrollView(
            VStack(
                20,
                Grid(
                    columns: [GridSize.Star(), GridSize.Auto],
                    rows: [GridSize.Auto],
                    VStack(
                        6,
                        Title(localization.GetString("platform.title", "Windows Platform Studio")),
                        Body(localization.GetString("platform.subtitle", string.Empty))
                            .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                            .TextWrapping(TextWrapping.WrapWholeWords))
                        .Grid(column: 0),
                    Button(localization.GetString("platform.refresh", "Refresh All Probes"), () => viewModel.RefreshAllCommand.Execute(null))
                        .VAlign(VerticalAlignment.Top)
                        .Grid(column: 1)),
                When(
                    !string.IsNullOrEmpty(state.StatusBanner),
                    () => InfoBar("UAC Elevation", state.StatusBanner)
                        with
                        {
                            IsOpen = true,
                            IsClosable = false
                        }),
                Grid(
                    columns: [GridSize.Star(), GridSize.Star()],
                    rows: [GridSize.Auto],
                    Card(
                        VStack(
                            12,
                            Subtitle(localization.GetString("platform.lifecycle.title", "Lifecycle")),
                            Body($"{state.LifecycleSummary} (Live Active={lifecycle.IsWindowActive})")
                                .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                                .TextWrapping(TextWrapping.Wrap),
                            ForEach(
                                state.LifecycleTimeline,
                                static (line, idx) => Caption(line)
                                    .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                                    .WithKey($"tl-{idx}")),
                            Button(localization.GetString("platform.lifecycle.simulate", "Simulate Protocol Deep-Link"), () => viewModel.SimulateProtocolDeepLinkCommand.Execute(null))
                                .AccentButton()))
                        .Margin(0, 0, 8, 0)
                        .Grid(column: 0),
                    Card(
                        VStack(
                            12,
                            Subtitle(localization.GetString("platform.elevation.title", "Elevation & UAC")),
                            Body(state.ElevationSummary)
                                .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                                .TextWrapping(TextWrapping.Wrap),
                            Button(localization.GetString("platform.elevation.uac", "Restart Elevated (UAC)"), () => viewModel.RestartElevatedCommand.Execute(null))))
                        .Margin(8, 0, 0, 0)
                        .Grid(column: 1)),
                Card(
                    VStack(
                        12,
                        Subtitle(localization.GetString("platform.registry.title", "HKCU Registry Sandbox")),
                        Caption(state.RegistryKeyPath).Foreground(Theme.Ref("TextFillColorSecondaryBrush")),
                        Grid(
                            columns: [GridSize.Px(220), GridSize.Star(), GridSize.Auto, GridSize.Auto],
                            rows: [GridSize.Auto],
                            TextBox(
                                state.RegistryValueName,
                                viewModel.SetRegistryValueName,
                                header: localization.GetString("platform.registry.name", "Value name"))
                                .Margin(0, 0, 12, 0)
                                .Grid(column: 0),
                            TextBox(
                                state.RegistryValueData,
                                viewModel.SetRegistryValueData,
                                header: localization.GetString("platform.registry.data", "String value"))
                                .Margin(0, 0, 12, 0)
                                .Grid(column: 1),
                            Button(localization.GetString("platform.registry.write", "Write & Verify"), () => viewModel.WriteAndVerifyRegistryCommand.Execute(null))
                                .AccentButton()
                                .VAlign(VerticalAlignment.Bottom)
                                .Margin(0, 0, 8, 0)
                                .Grid(column: 2),
                            Button(localization.GetString("platform.registry.cleanup", "Clean Sandbox"), () => viewModel.CleanRegistrySandboxCommand.Execute(null))
                                .VAlign(VerticalAlignment.Bottom)
                                .Grid(column: 3)),
                        Body(state.RegistryFeedback)
                            .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                            .TextWrapping(TextWrapping.Wrap))),
                Card(
                    VStack(
                        12,
                        Subtitle(localization.GetString("platform.files.title", "File & Protected Directory Probe")),
                        HStack(
                            8,
                            Button(localization.GetString("platform.files.presetData", "App Data Dir"), () => viewModel.SelectAppDataPresetCommand.Execute(null)),
                            Button(localization.GetString("platform.files.presetProgramFiles", "Program Files"), () => viewModel.SelectProgramFilesPresetCommand.Execute(null)),
                            Button(localization.GetString("platform.files.presetHosts", "System32 Hosts"), () => viewModel.SelectHostsPresetCommand.Execute(null))),
                        Grid(
                            columns: [GridSize.Star(), GridSize.Auto],
                            rows: [GridSize.Auto],
                            TextBox(state.ProbeTargetPath, viewModel.SetProbeTargetPath)
                                .AutomationName(localization.GetString("platform.files.title", "Target path"))
                                .Margin(0, 0, 12, 0)
                                .Grid(column: 0),
                            Button(localization.GetString("platform.files.probe", "Probe Path"), () => viewModel.ProbeSelectedPathCommand.Execute(null))
                                .AccentButton()
                                .Grid(column: 1)),
                        Body(state.ProbeFeedback)
                            .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                            .TextWrapping(TextWrapping.Wrap))),
                Card(
                    VStack(
                        12,
                        Subtitle(localization.GetString("platform.network.title", "Live Network Interfaces")),
                        Body(state.NetworkSummary)
                            .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                            .TextWrapping(TextWrapping.Wrap),
                        VStack(
                            8,
                            ForEach(
                                state.Adapters,
                                static adapter => Border(
                                    VStack(
                                        4,
                                        BodyStrong(adapter.Header),
                                        Caption(adapter.Detail)
                                            .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                                            .TextWrapping(TextWrapping.Wrap)))
                                    .Padding(12, 8)
                                    .CornerRadius(6)
                                    .Background(Theme.Ref("SubtleFillColorSecondaryBrush"))
                                    .WithKey(adapter.Id))))))
            .Padding(28));
    }
}
