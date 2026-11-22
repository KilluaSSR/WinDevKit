using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Reactor.Core;

namespace Killua.DevKit.Reactor.Theming;

public enum ThemeMode
{
    System,
    Light,
    Dark
}

public interface IThemeService : INotifyPropertyChanged
{
    ThemeMode Mode { get; }

    BackdropKind Backdrop { get; }

    void SetMode(ThemeMode mode);

    void SetBackdrop(BackdropKind backdrop);
}
