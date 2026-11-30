using Killua.DevKit.Modules;

namespace Killua.DevKit.SampleModule;

[DevKitService]
public sealed class AboutInfoProvider(IDevKitEnvironment environment)
{
    public string AppId => environment.AppId;

    public string AppVersion => environment.Version.ToString();

    public bool IsPackaged => environment.IsPackaged;

    public string DataDirectory => environment.DataDirectory;

    public string Message =>
        $"This page lives in Killua.DevKit.SampleModule and was registered automatically for {environment.AppId}.";
}
