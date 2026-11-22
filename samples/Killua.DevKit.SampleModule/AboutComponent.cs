using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.SampleModule;

[Route("about")]
[NavItem("About", Icon = "\uE946", Order = 100, Footer = true)]
public sealed class AboutComponent : DevKitComponent
{
    public override Element Render()
    {
        var info = UseService<AboutInfoProvider>();
        var settings = UseService<ModuleSettings>();
        UseModel(settings);

        return VStack(
            16,
            Title("About"),
            TextBlock(info.Message),
            ToggleSwitch(
                settings.ShowDetails,
                value => settings.ShowDetails = value,
                header: "Show details"),
            When(
                settings.ShowDetails,
                () => TextBlock("Route, navigation item, settings and DI registration were generated from this assembly's attributes.")
                    .Opacity(0.7)))
        .Padding(32);
    }
}

