using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Gallery.Features.Diagnostics;

[Route("diagnostics")]
[NavItem("Diagnostics & Logs", LabelKey = "nav.diagnostics", Group = "Capabilities", GroupKey = "nav.group.capabilities", Icon = "\uE9F9", Order = 30)]
public sealed class DiagnosticsComponent : DevKitComponent
{
    public override Element Render()
    {
        var viewModel = UseViewModel<DiagnosticsViewModel>();
        var localization = UseLocalization();
        var state = viewModel.UiState;

        return ScrollView(
            VStack(
                20,
                VStack(
                    6,
                    Title(localization.GetString("diag.title", "Diagnostics & Structured Logs")),
                    Body(localization.GetString("diag.subtitle", string.Empty))
                        .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                        .TextWrapping(TextWrapping.WrapWholeWords),
                    Caption(state.FileLogSummary)
                        .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))),
                Card(
                    VStack(
                        12,
                        Grid(
                            columns: [GridSize.Star(), GridSize.Px(180)],
                            rows: [GridSize.Auto],
                            TextBox(
                                state.SearchText,
                                viewModel.SetSearchText,
                                placeholderText: localization.GetString("diag.search", "Filter logs..."))
                                .AutomationName(localization.GetString("diag.search", "Filter logs"))
                                .Margin(0, 0, 12, 0)
                                .Grid(column: 0),
                            ComboBox(DiagnosticsViewModel.LevelLabels, state.LevelIndex, viewModel.SetLevelIndex)
                                .AutomationName("Minimum log level")
                                .HAlign(HorizontalAlignment.Stretch)
                                .Grid(column: 1)),
                        HStack(
                            8,
                            Button(localization.GetString("diag.emitInfo", "Emit Info"), () => viewModel.EmitInfoCommand.Execute(null))
                                .AccentButton(),
                            Button(localization.GetString("diag.emitWarn", "Emit Warning"), () => viewModel.EmitWarningCommand.Execute(null)),
                            Button(localization.GetString("diag.emitError", "Emit Error"), () => viewModel.EmitErrorCommand.Execute(null)),
                            Button(localization.GetString("diag.refresh", "Refresh"), () => viewModel.RefreshCommand.Execute(null)),
                            Button(localization.GetString("diag.clear", "Clear"), () => viewModel.ClearLogsCommand.Execute(null))))),
                Card(
                    VStack(
                        8,
                        Subtitle($"Entries ({state.Entries.Count})"),
                        ForEach(
                            state.Entries,
                            static entry => Border(
                                VStack(
                                    2,
                                    Caption(entry.Header)
                                        .Foreground(entry.Level >= LogLevel.Warning
                                            ? Theme.Ref("AccentTextFillColorPrimaryBrush")
                                            : Theme.Ref("TextFillColorSecondaryBrush")),
                                    Body(entry.Message).TextWrapping(TextWrapping.Wrap)))
                                .Padding(12, 8)
                                .CornerRadius(6)
                                .Background(Theme.Ref("SubtleFillColorSecondaryBrush"))
                                .WithKey(entry.Key)))))
            .Padding(28));
    }
}
