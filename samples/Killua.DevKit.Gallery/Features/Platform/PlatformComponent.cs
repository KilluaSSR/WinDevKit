using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Gallery.Features.Platform;

[Route("platform")]
[NavItem("Platform", Icon = "\uE7F8", Order = 20)]
public sealed class PlatformComponent : DevKitComponent
{
    public override Element Render()
    {
        var viewModel = UseViewModel<PlatformViewModel>();
        var state = viewModel.UiState;

        return ScrollView(
            VStack(
                16,
                Title("Platform services"),
                TextBlock("Network").Bold(),
                TextBlock(state.NetworkSummary).Set(static text => text.TextWrapping = TextWrapping.Wrap),
                TextBlock(state.NetworkInterfaces).Opacity(0.7).Set(static text => text.TextWrapping = TextWrapping.Wrap),
                TextBlock("Registry").Bold(),
                TextBlock(state.RegistrySummary).Set(static text => text.TextWrapping = TextWrapping.Wrap),
                TextBlock("Files").Bold(),
                TextBlock(state.FileSummary).Set(static text => text.TextWrapping = TextWrapping.Wrap),
                TextBlock(state.ProtectedFileSummary).Set(static text => text.TextWrapping = TextWrapping.Wrap),
                TextBlock("Elevation").Bold(),
                TextBlock(state.AdminSummary).Set(static text => text.TextWrapping = TextWrapping.Wrap),
                HStack(
                    12,
                    Button("Refresh", () => viewModel.RefreshCommand.Execute(null)),
                    Button("Restart elevated (UAC)", () => viewModel.RestartElevatedCommand.Execute(null))),
                TextBlock(state.Message).Opacity(0.7).Set(static text => text.TextWrapping = TextWrapping.Wrap))
            .Padding(32));
    }
}
