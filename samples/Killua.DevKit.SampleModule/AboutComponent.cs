using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Components;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.SampleModule;

[Route("about")]
[NavItem("About", LabelKey = "nav.about", Icon = "\uE946", Order = 100, Footer = true)]
public sealed class AboutComponent : DevKitComponent
{
    public override Element Render()
    {
        var info = UseService<AboutInfoProvider>();
        var settings = UseService<ModuleSettings>();
        var localization = UseLocalization();
        UseModel(settings);

        return ScrollView(
            VStack(
                20,
                VStack(
                    6,
                    Title(localization.GetString("about.title", "About")),
                    Body(localization.GetString("about.subtitle", info.Message))
                        .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                        .TextWrapping(TextWrapping.WrapWholeWords)),
                Card(
                    VStack(
                        12,
                        Subtitle(localization.GetString("about.envTitle", "Environment")),
                        KeyValueRow("AppId", info.AppId),
                        KeyValueRow("Version", info.AppVersion),
                        KeyValueRow("Packaged (MSIX)", info.IsPackaged ? "Yes" : "No"),
                        KeyValueRow("DataDirectory", info.DataDirectory))),
                Card(
                    VStack(
                        12,
                        ToggleSwitch(
                            settings.ShowDetails,
                            value => settings.ShowDetails = value,
                            header: localization.GetString("about.showDetails", "Show details")),
                        When(
                            settings.ShowDetails,
                            () => InfoBar("Killua.DevKit.SampleModule", localization.GetString("about.details", info.Message))
                                with
                                {
                                    IsOpen = true,
                                    IsClosable = false
                                }))))
            .Padding(28));
    }

    private static GridElement KeyValueRow(string label, string value) =>
        Grid(
            columns: [GridSize.Px(160), GridSize.Star()],
            rows: [GridSize.Auto],
            BodyStrong(label).Grid(column: 0),
            Body(value)
                .Foreground(Theme.Ref("TextFillColorSecondaryBrush"))
                .TextWrapping(TextWrapping.Wrap)
                .Grid(column: 1));
}
