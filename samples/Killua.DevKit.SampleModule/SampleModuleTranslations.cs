using Killua.DevKit.Localization;
using Killua.DevKit.Modules;

namespace Killua.DevKit.SampleModule;

[DevKitService]
public sealed class SampleModuleTranslations : ITranslationSource
{
    private readonly DictionaryTranslationSource _source = new();

    public SampleModuleTranslations()
    {
        _source.AddRange(
            "en-US",
            new Dictionary<string, string>
            {
                ["nav.about"] = "About Module",
                ["about.title"] = "About & Cross-Assembly Discovery",
                ["about.subtitle"] = "This feature lives in a separate class library (Killua.DevKit.SampleModule) and was wired at compile time with zero reflection.",
                ["about.envTitle"] = "Host Environment Snapshot",
                ["about.showDetails"] = "Show generated catalog architecture notes",
                ["about.details"] = "DevKitGenerator emitted ModuleCatalog, RouteCatalog, SettingsCatalog, and SampleModuleTranslations in Killua.DevKit.SampleModule, and the host app's [ModuleInitializer] discovered them via [DevKitGeneratedNamespace]."
            });

        _source.AddRange(
            "zh-CN",
            new Dictionary<string, string>
            {
                ["nav.about"] = "关于模块",
                ["about.title"] = "关于与跨程序集自动发现",
                ["about.subtitle"] = "本页面位于独立类库 Killua.DevKit.SampleModule 中，在编译期零反射自动接入宿主导航栏、设置中心与多语言系统。",
                ["about.envTitle"] = "宿主运行环境快照",
                ["about.showDetails"] = "显示编译期目录生成架构说明",
                ["about.details"] = "DevKitGenerator 在模块程序集中生成了 ModuleCatalog、RouteCatalog、SettingsCatalog，并自动转发 SampleModuleTranslations；宿主程序集通过 [DevKitGeneratedNamespace] 在 Main 执行前完成全部装配。"
            });
    }

    public IReadOnlyCollection<string> GetLocales() => _source.GetLocales();

    public string? GetString(string locale, string? scope, string key) =>
        _source.GetString(locale, scope, key);
}
