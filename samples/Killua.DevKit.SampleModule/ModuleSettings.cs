using Killua.DevKit.Settings;

namespace Killua.DevKit.SampleModule;

public sealed partial class ModuleSettings : DevKitSettings
{
    [Setting(Key = "sampleModule.showDetails", Default = true, Group = "About", Label = "Show details", Order = 0)]
    public partial bool ShowDetails { get; set; }
}
