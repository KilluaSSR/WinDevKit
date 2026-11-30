using Killua.DevKit.Reactor.Theming;
using Killua.DevKit.Settings;
using Microsoft.UI.Reactor.Core;

namespace Killua.DevKit.Gallery;

public sealed partial class AppSettings : DevKitSettings
{
    [Setting(Key = "gallery.theme", Default = ThemeMode.System, Group = "Appearance", Label = "Theme", Order = 0)]
    public partial ThemeMode Theme { get; set; }

    [Setting(Key = "gallery.backdrop", Default = BackdropKind.Mica, Group = "Appearance", Label = "Window backdrop", Order = 1)]
    public partial BackdropKind Backdrop { get; set; }

    [Setting(Key = "gallery.language", Default = "", Group = "Appearance", Label = "Language", Order = 2)]
    public partial string Language { get; set; }

    [Setting(Key = "gallery.useSystemAccent", Default = true, Group = "Appearance", Label = "Use system accent", Order = 3)]
    public partial bool UseSystemAccent { get; set; }

    [Setting(Key = "gallery.pageSize", Default = 50, Min = 10, Max = 200, Group = "Data", Label = "Page size", Order = 10)]
    public partial int PageSize { get; set; }

    [Setting(Key = "gallery.telemetryGate", Default = true, Group = "Policies", Label = "Allow protected actions", Order = 20)]
    public partial bool TelemetryGateEnabled { get; set; }
}
