using Killua.DevKit.Modules;

namespace Killua.DevKit.SampleModule;

/// <summary>Registered by <see cref="DevKitServiceAttribute"/>; no module file is required.</summary>
[DevKitService]
public sealed class AboutInfoProvider(IDevKitEnvironment environment)
{
    public string Message =>
        $"This page lives in Killua.DevKit.SampleModule and was registered automatically for {environment.AppId}.";
}
