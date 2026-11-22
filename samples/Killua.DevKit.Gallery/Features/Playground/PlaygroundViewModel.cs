using CommunityToolkit.Mvvm.Input;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Reactor.Navigation;

namespace Killua.DevKit.Gallery.Features.Playground;

public sealed record PlaygroundState(string Message);

public sealed partial class PlaygroundViewModel(INavigationService navigation)
    : DevKitViewModelBase<PlaygroundState>(new PlaygroundState("No parameter was supplied."))
{
    public override void OnNavigatedTo(object? parameter)
    {
        if (parameter is PlaygroundArgs args)
        {
            SetState(new PlaygroundState(args.Message));
        }
    }

    [RelayCommand]
    private void GoBack() => navigation.GoBack();
}
