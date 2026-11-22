using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Gallery.Features.Home;

[Route("home", Start = true)]
[NavItem("Home", Icon = "\uE80F", Order = 0)]
public sealed class HomeComponent : DevKitComponent
{
    public override Element Render()
    {
        var viewModel = UseViewModel<HomeViewModel>();
        var state = viewModel.UiState;

        return ScrollView(
            VStack(
                20,
                Title("Killua DevKit"),
                TextBlock(state.Greeting),
                TextBlock(state.NetworkSummary).Opacity(0.7),
                When(state.IsLoading, () => TextBlock("Loading...").Opacity(0.7)),
                When(state.Error is not null, () => TextBlock(state.Error ?? string.Empty).Opacity(0.7)),
                HStack(
                    12,
                    Button("Increment", () => viewModel.IncrementCommand.Execute(null)),
                    TextBlock($"{state.Count}")),
                Button(
                    "Open playground with a typed parameter",
                    () => viewModel.OpenPlaygroundCommand.Execute(null)),
                TextBlock("Route, navigation item and service registration are generated from attributes.")
                    .Opacity(0.7))
            .Padding(32));
    }
}
