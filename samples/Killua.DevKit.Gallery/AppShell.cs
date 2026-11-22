using Killua.DevKit.Reactor.Shell;
using Microsoft.UI.Reactor.Core;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Gallery;

/// <summary>Root component. The DevKit shell owns navigation, title bar and theming.</summary>
public sealed class AppShell : Component
{
    public override Element Render() => Component<DevKitShell>();
}
