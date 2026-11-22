using Killua.DevKit.Gallery;
using Killua.DevKit.Reactor.Hosting;

DevKitApp.Run<AppShell>(
    new DevKitOptions
    {
        AppId = "Killua.DevKit.Gallery",
        Title = "Gallery",
        Width = 1180,
        Height = 760
    },
    builder => builder.BindTheme(AppSettings.ThemeSetting));

