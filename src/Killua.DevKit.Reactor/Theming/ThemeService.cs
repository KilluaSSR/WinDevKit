using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Reactor.Core;

namespace Killua.DevKit.Reactor.Theming;

internal sealed class ThemeService(ThemeMode mode, BackdropKind backdrop) : ObservableObject, IThemeService
{
    private ThemeMode _mode = mode;
    private BackdropKind _backdrop = backdrop;

    public ThemeMode Mode => _mode;

    public BackdropKind Backdrop => _backdrop;

    public void SetMode(ThemeMode mode) => SetProperty(ref _mode, mode);

    public void SetBackdrop(BackdropKind backdrop) => SetProperty(ref _backdrop, backdrop);
}
