using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Killua.DevKit.Gallery.DevKit.Navigation;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Reactor.Navigation;

namespace Killua.DevKit.Gallery.Features.Playground;

public sealed record PlaygroundArgs(
    string Message,
    string Scenario,
    DateTimeOffset OpenedAt,
    int HopCount = 1);

public sealed record PlaygroundState(
    string Message,
    string Scenario,
    string OpenedAtText,
    int HopCount,
    bool CanGoBack,
    bool CanGoForward);

public sealed partial class PlaygroundViewModel(INavigationService navigation)
    : DevKitViewModelBase<PlaygroundState>(new PlaygroundState(
        "Direct navigation",
        "Manual",
        DateTimeOffset.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture),
        1,
        navigation.CanGoBack,
        navigation.CanGoForward))
{
    public override void OnNavigatedTo(object? parameter)
    {
        if (parameter is PlaygroundArgs args)
        {
            SetState(new PlaygroundState(
                args.Message,
                args.Scenario,
                args.OpenedAt.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
                args.HopCount,
                navigation.CanGoBack,
                navigation.CanGoForward));
            return;
        }

        UpdateState(state => state with
        {
            CanGoBack = navigation.CanGoBack,
            CanGoForward = navigation.CanGoForward
        });
    }

    [RelayCommand]
    private void PushNextHop()
    {
        var nextHop = UiState.HopCount + 1;
        navigation.GoToPlayground(new PlaygroundArgs(
            $"{UiState.Message} -> Hop #{nextHop}",
            UiState.Scenario,
            DateTimeOffset.Now,
            nextHop));
    }

    [RelayCommand]
    private void ReplacePayload()
    {
        var replaced = new PlaygroundArgs(
            $"Replaced in-place at {DateTimeOffset.Now:HH:mm:ss}",
            $"{UiState.Scenario} (Replaced)",
            DateTimeOffset.Now,
            UiState.HopCount);
        navigation.Replace(Routes.Playground(replaced));
    }

    [RelayCommand]
    private void GoBack()
    {
        if (!navigation.GoBack())
        {
            navigation.Reset(Routes.Home);
        }
    }

    [RelayCommand]
    private void ResetToHome() => navigation.Reset(Routes.Home);
}
