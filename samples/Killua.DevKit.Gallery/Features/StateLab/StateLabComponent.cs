using System.Globalization;
using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Gallery.Features.StateLab;

[Route("state-lab")]
[NavItem("State & Guards", LabelKey = "nav.stateLab", Group = "Capabilities", GroupKey = "nav.group.capabilities", Icon = "\uE9D9", Order = 10)]
public sealed class StateLabComponent : DevKitComponent
{
    public override Element Render()
    {
        var viewModel = UseViewModel<StateLabViewModel>();
        var localization = UseLocalization();
        var state = viewModel.UiState;

        return ScrollView(
            VStack(
                20,
                VStack(
                    6,
                    Title(localization.GetString("state.title", "State, Gates & Navigation Guard")),
                    Body(localization.GetString("state.subtitle", string.Empty))
                        .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                        .TextWrapping(TextWrapping.WrapWholeWords)),
                Card(
                    VStack(
                        14,
                        Grid(
                            columns: [GridSize.Star(), GridSize.Auto],
                            rows: [GridSize.Auto],
                            Subtitle(localization.GetString("state.data.title", "DataState<T> & Outcome<T>")).Grid(column: 0),
                            Caption(string.Create(
                                CultureInfo.InvariantCulture,
                                $"Status={state.Items.Status}  ·  HasValue={state.Items.HasValue}  ·  SelectSubscribe={state.SelectSubscribeHits} / TotalUpdates={state.TotalStateUpdates}"))
                                .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                                .VAlign(VerticalAlignment.Center)
                                .Grid(column: 1)),
                        HStack(
                            8,
                            Button(localization.GetString("state.data.load", "Load Ready"), () => viewModel.LoadReadyCommand.Execute(null))
                                .AccentButton(),
                            Button(localization.GetString("state.data.refresh", "Refresh Keeping Previous"), () => viewModel.RefreshKeepingPreviousCommand.Execute(null)),
                            Button(localization.GetString("state.data.empty", "Simulate Empty"), () => viewModel.SimulateEmptyCommand.Execute(null)),
                            Button(localization.GetString("state.data.fault", "Simulate Fault"), () => viewModel.SimulateFaultCommand.Execute(null)),
                            Button(localization.GetString("state.data.cancel", "Cancel"), () => viewModel.CancelInFlightCommand.Execute(null))
                                .IsEnabled(state.Items.IsLoading)),
                        When(
                            state.Items.IsLoading,
                            () => HStack(
                                10,
                                ProgressRing().Size(20, 20),
                                Body(state.Items.HasValue
                                    ? "Refreshing in background while keeping cached snapshot visible..."
                                    : "Loading initial dataset..."))),
                        When(
                            state.Items.IsFaulted && state.Items.Error is not null,
                            () => (InfoBar("Outcome.Failure -> DataState.Faulted", state.Items.Error?.Message ?? string.Empty)
                                with
                                {
                                    IsOpen = true,
                                    IsClosable = false
                                }).Error()),
                        When(
                            state.Items.IsEmpty,
                            () => InfoBar("DataState.Empty", "Query succeeded with 0 items (HasValue == False).")
                                with
                                {
                                    IsOpen = true,
                                    IsClosable = false
                                }),
                        When(
                            state.Items.Value is { Count: > 0 },
                            () => VStack(
                                8,
                                ForEach(
                                    state.Items.Value ?? [],
                                    static item => Border(
                                        Grid(
                                            columns: [GridSize.Px(90), GridSize.Star(), GridSize.Auto],
                                            rows: [GridSize.Auto],
                                            BodyStrong(item.Id).Grid(column: 0),
                                            Body(item.Title).Grid(column: 1),
                                            Caption(item.Status)
                                                .Foreground(Theme.Ref("AccentTextFillColorPrimaryBrush"))
                                                .VAlign(VerticalAlignment.Center)
                                                .Grid(column: 2)))
                                        .Padding(12, 8)
                                        .CornerRadius(6)
                                        .Background(Theme.Ref("SubtleFillColorSecondaryBrush"))
                                        .WithKey(item.Id)))))),
                Card(
                    VStack(
                        14,
                        Subtitle(localization.GetString("state.gate.title", "Composable IGate Policy Sandbox")),
                        HStack(
                            24,
                            ToggleSwitch(
                                state.FeatureFlagOpen,
                                viewModel.SetFeatureFlag,
                                header: localization.GetString("state.gate.feature", "Feature flag open")),
                            ToggleSwitch(
                                state.MaintenanceActive,
                                viewModel.SetMaintenance,
                                header: localization.GetString("state.gate.maintenance", "Maintenance window active")),
                            ToggleSwitch(
                                state.RequireOnline,
                                viewModel.SetRequireOnline,
                                header: localization.GetString("state.gate.requireOnline", "Require online"))),
                        HStack(
                            12,
                            Button(localization.GetString("state.gate.execute", "Execute Gated Operation"), () => viewModel.ExecuteGatedActionCommand.Execute(null))
                                .AccentButton()
                                .IsEnabled(state.IsGateOpen),
                            Body($"Gate.IsOpen = {state.IsGateOpen}  ·  {state.GateExecutionMessage}")
                                .VAlign(VerticalAlignment.Center)
                                .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))))),
                Card(
                    VStack(
                        14,
                        Subtitle(localization.GetString("state.guard.title", "Navigation Guard (CanNavigateFrom)")),
                        Body(localization.GetString("state.guard.desc", string.Empty))
                            .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                            .TextWrapping(TextWrapping.WrapWholeWords),
                        ToggleSwitch(
                            state.HasUnsavedChanges,
                            viewModel.SetHasUnsavedChanges,
                            header: localization.GetString("state.guard.lock", "Has unsaved changes")),
                        TextBox(
                            state.DraftText,
                            viewModel.SetDraftText,
                            header: localization.GetString("state.guard.draft", "Draft content")),
                        When(
                            state.HasUnsavedChanges,
                            () => (InfoBar(
                                "Navigation Guard Active",
                                string.Create(
                                    CultureInfo.InvariantCulture,
                                    $"Leaving this route is currently blocked by CanNavigateFrom(). Intercepted attempts: {state.BlockedNavigationAttempts}"))
                                with
                                {
                                    IsOpen = true,
                                    IsClosable = false
                                }).Warning()),
                        HStack(
                            10,
                            Button(localization.GetString("state.guard.save", "Save Draft & Unlock"), () => viewModel.SaveDraftCommand.Execute(null))
                                .AccentButton()
                                .IsEnabled(state.HasUnsavedChanges),
                            Button(localization.GetString("state.guard.discard", "Discard Changes"), () => viewModel.DiscardDraftCommand.Execute(null))
                                .IsEnabled(state.HasUnsavedChanges)))))
            .Padding(28));
    }
}
