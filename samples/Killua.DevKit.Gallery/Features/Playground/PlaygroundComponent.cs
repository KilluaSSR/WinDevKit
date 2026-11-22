using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Gallery.Features.Playground;

public sealed record PlaygroundArgs(string Message);

[Route("playground")]
[RouteParameter(typeof(PlaygroundArgs))]
public sealed class PlaygroundComponent : DevKitComponent
{
    public override Element Render()
    {
        var viewModel = UseViewModel<PlaygroundViewModel>();

        return VStack(
            16,
            Title("Playground"),
            TextBlock(viewModel.UiState.Message),
            Button("Go back", () => viewModel.GoBackCommand.Execute(null)))
        .Padding(32);
    }
}
