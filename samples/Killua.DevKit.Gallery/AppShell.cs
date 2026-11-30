using Killua.DevKit.Reactor.Shell;
using Microsoft.UI.Reactor.Core;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Gallery;

public sealed class AppShell : Component
{
    public override Element Render() => Component<DevKitShell>();
}
