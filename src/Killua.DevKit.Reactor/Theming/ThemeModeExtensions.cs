using Microsoft.UI.Reactor;
using Microsoft.UI.Xaml;

namespace Killua.DevKit.Reactor.Theming;

public static class ThemeModeExtensions
{
    public static ElementTheme ToElementTheme(this ThemeMode mode) => mode switch
    {
        ThemeMode.Light => ElementTheme.Light,
        ThemeMode.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default
    };

    public static WindowTitleBarTheme ToTitleBarTheme(this ThemeMode mode) => mode switch
    {
        ThemeMode.Light => WindowTitleBarTheme.Light,
        ThemeMode.Dark => WindowTitleBarTheme.Dark,
        _ => WindowTitleBarTheme.UseDefaultAppMode
    };
}
