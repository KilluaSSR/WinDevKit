using Killua.DevKit.Settings;
using Killua.DevKit.Reactor.Theming;

namespace Killua.DevKit.Gallery;

public sealed partial class AppSettings : DevKitSettings
{
    [Setting(Key = "gallery.theme", Default = ThemeMode.System, Group = "Appearance", Label = "Theme", Order = 0)]
    public partial ThemeMode Theme { get; set; }

    [Setting(Key = "gallery.useSystemAccent", Default = true, Group = "Appearance", Label = "Use system accent", Order = 1)]
    public partial bool UseSystemAccent { get; set; }

    [Setting(Key = "gallery.pageSize", Default = 50, Min = 10, Max = 200, Group = "Data", Label = "Page size", Order = 10)]
    public partial int PageSize { get; set; }
}

