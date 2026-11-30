using Killua.DevKit.Gallery;
using Killua.DevKit.Gallery.DevKit.Navigation;
using Killua.DevKit.Gallery.Features.Playground;
using Killua.DevKit.Lifecycle;
using Killua.DevKit.Reactor.Hosting;

DevKitApp.Run<AppShell>(
    new DevKitOptions
    {
        AppId = "Killua.DevKit.Gallery",
        Title = "Killua DevKit Workbench",
        TitleKey = "app.title",
        SingleInstance = true,
        Width = 1280,
        Height = 840,
        MinWidth = 900,
        MinHeight = 620
    },
    builder => builder
        .BindTheme(AppSettings.ThemeSetting)
        .BindBackdrop(AppSettings.BackdropSetting)
        .BindLocale(AppSettings.LanguageSetting)
        .MapActivation(static activation =>
            activation.Kind == AppActivationKind.Protocol &&
            activation.ProtocolUri is { Host: "playground" } uri
                ? Routes.Playground(new PlaygroundArgs(
                    $"Protocol Activation: {uri}",
                    "DeepLink",
                    DateTimeOffset.Now,
                    1))
                : null));
