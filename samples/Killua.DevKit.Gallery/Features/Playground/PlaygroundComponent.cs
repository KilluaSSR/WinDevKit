using System.Globalization;
using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Gallery.Features.Playground;

[Route("playground")]
[RouteParameter(typeof(PlaygroundArgs))]
public sealed class PlaygroundComponent : DevKitComponent
{
    public override Element Render()
    {
        var viewModel = UseViewModel<PlaygroundViewModel>();
        var args = UseRouteArgs<PlaygroundArgs>();
        var localization = UseLocalization();
        var state = viewModel.UiState;

        return ScrollView(
            VStack(
                20,
                VStack(
                    6,
                    Title(localization.GetString("playground.title", "Typed Route Playground")),
                    Body(localization.GetString("playground.subtitle", string.Empty))
                        .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                        .TextWrapping(TextWrapping.WrapWholeWords)),
                InfoBar($"Scenario: {args.Scenario}  |  Hop #{state.HopCount}", state.Message)
                    with
                    {
                        IsOpen = true,
                        IsClosable = false
                    },
                Card(
                    VStack(
                        12,
                        Subtitle("UseRouteArgs<PlaygroundArgs>() & Stack State"),
                        Row("Payload Message", args.Message),
                        Row("Scenario", args.Scenario),
                        Row("Opened At", state.OpenedAtText),
                        Row("Hop Count", state.HopCount.ToString(CultureInfo.InvariantCulture)),
                        Row("CanGoBack", state.CanGoBack ? "True" : "False"))),
                Card(
                    HStack(
                        12,
                        Button(localization.GetString("playground.nextHop", "Push Next Hop"), () => viewModel.PushNextHopCommand.Execute(null))
                            .AccentButton(),
                        Button(localization.GetString("playground.replace", "Replace"), () => viewModel.ReplacePayloadCommand.Execute(null)),
                        Button(localization.GetString("playground.back", "Go Back"), () => viewModel.GoBackCommand.Execute(null)),
                        Button(localization.GetString("playground.resetHome", "Reset to Overview"), () => viewModel.ResetToHomeCommand.Execute(null)))))
            .Padding(28));
    }

    private static GridElement Row(string key, string value) =>
        Grid(
            columns: [GridSize.Px(180), GridSize.Star()],
            rows: [GridSize.Auto],
            BodyStrong(key).Grid(column: 0),
            Body(value)
                .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                .TextWrapping(TextWrapping.Wrap)
                .Grid(column: 1));
}
