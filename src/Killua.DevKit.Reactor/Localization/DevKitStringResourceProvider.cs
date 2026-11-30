using Killua.DevKit.Localization;
using Microsoft.UI.Reactor.Localization;

namespace Killua.DevKit.Reactor.Localization;

internal sealed class DevKitStringResourceProvider(ILocalizationService localization) : IStringResourceProvider
{
    public string? GetString(string locale, string ns, string key) =>
        localization.TryGetString(locale, ns, key);
}
