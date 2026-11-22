using CommunityToolkit.Mvvm.Input;
using Killua.DevKit.Gallery.DevKit.Navigation;
using Killua.DevKit.Gallery.Features.Playground;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Network;
using Killua.DevKit.Reactor.Navigation;

namespace Killua.DevKit.Gallery.Features.Home;

public sealed record HomeState(string Greeting, int Count, bool IsLoading, string? Error, string NetworkSummary);

public sealed partial class HomeViewModel(INavigationService navigation, INetworkMonitor network)
    : DevKitViewModelBase<HomeState>(
        new HomeState("Generated routes, discovered modules and write-through settings in one place.", 0, false, null, Describe(network.Current)))
{
    public override async ValueTask OnNavigatedToAsync(object? parameter, CancellationToken cancellationToken)
    {
        UpdateState(state => state with { IsLoading = true, Error = null });

        await RunAsync(async token =>
        {
            await Task.Delay(250, token);
            UpdateState(state => state with
            {
                Greeting = "Loaded through a typed UiState.",
                IsLoading = false,
                NetworkSummary = Describe(network.Current)
            });
        });
    }

    [RelayCommand]
    private void Increment() => UpdateState(state => state with { Count = state.Count + 1 });

    [RelayCommand]
    private void OpenPlayground() =>
        navigation.GoToPlayground(new PlaygroundArgs($"Opened at {DateTimeOffset.Now:T}"));

    protected override void OnError(Exception exception) =>
        UpdateState(state => state with { IsLoading = false, Error = exception.Message });

    private static string Describe(NetworkStatus status) =>
        status.IsConnected
            ? status.HasInternet == true ? "Network: internet available" : "Network: connected"
            : "Network: offline";
}
