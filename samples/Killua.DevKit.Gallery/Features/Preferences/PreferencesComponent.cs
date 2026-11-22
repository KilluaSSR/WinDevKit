using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Gallery.Features.Preferences;

[Route("preferences")]
[NavItem("Preferences", Icon = "\uE713", Order = 10)]
public sealed class PreferencesComponent : DevKitComponent
{
    public override Element Render()
    {
        var viewModel = UseViewModel<PreferencesViewModel>();
        var state = viewModel.UiState;

        return ScrollView(
            VStack(
                20,
                Title("Preferences"),
                TextBlock("Values persist through the platform backend and apply immediately.").Opacity(0.7),
                ToggleSwitch(
                    state.IsDarkTheme,
                    viewModel.SetDarkTheme,
                    header: "Force dark theme"),
                ToggleSwitch(
                    state.UseSystemAccent,
                    viewModel.SetUseSystemAccent,
                    header: "Use system accent"),
                TextBlock("Page size"),
                Slider(
                    state.PageSize,
                    10,
                    200,
                    viewModel.SetPageSize)
                    .Width(360)
                    .HAlign(Microsoft.UI.Xaml.HorizontalAlignment.Left),
                TextBlock(state.StoragePath).Opacity(0.7))
            .Padding(32));
    }
}
