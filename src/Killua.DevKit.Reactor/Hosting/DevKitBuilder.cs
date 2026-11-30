using System.Reflection;
using System.Text.Json;
using Killua.DevKit.Lifecycle;
using Killua.DevKit.Localization;
using Killua.DevKit.Modules;
using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Navigation;
using Killua.DevKit.Reactor.Theming;
using Killua.DevKit.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Killua.DevKit.Reactor.Hosting;

public sealed class DevKitBuilder(Assembly entryAssembly)
{
    private readonly List<Action<IServiceCollection, IDevKitEnvironment>> _moduleCatalogs = [];
    private readonly List<Action<RouteTable, RouteFactory>> _routeCatalogs = [];
    private readonly List<Action<IServiceCollection>> _settingsCatalogs = [];
    private readonly DictionaryTranslationSource _translations = new();

    public Assembly EntryAssembly { get; } = entryAssembly;

    public IServiceCollection Services { get; } = new ServiceCollection().AddLogging();

    public JsonSerializerOptions SettingsJson { get; } = new(JsonSerializerDefaults.Web);

    internal IReadOnlyList<Action<IServiceCollection, IDevKitEnvironment>> ModuleCatalogs => _moduleCatalogs;

    internal IReadOnlyList<Action<RouteTable, RouteFactory>> RouteCatalogs => _routeCatalogs;

    internal IReadOnlyList<Action<IServiceCollection>> SettingsCatalogs => _settingsCatalogs;

    internal SettingDefinition<ThemeMode>? ThemeSetting { get; private set; }

    internal SettingDefinition<Microsoft.UI.Reactor.Core.BackdropKind>? BackdropSetting { get; private set; }

    internal SettingDefinition<string>? LocaleSetting { get; private set; }

    internal DictionaryTranslationSource Translations => _translations;

    internal List<Action<ISettingsStore>> SettingBindings { get; } = [];

    internal List<Action<AppActivation, IServiceProvider>> ActivationCallbacks { get; } = [];

    internal List<Func<AppActivation, Route?>> ActivationRoutes { get; } = [];

    public DevKitBuilder BindSetting<T>(SettingDefinition<T> definition, Action<T> apply)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(apply);

        SettingBindings.Add(store =>
        {
            apply(store.Get(definition));
            store.Changed += (_, args) =>
            {
                if (string.Equals(args.Key, definition.Key, StringComparison.Ordinal))
                {
                    apply(store.Get(definition));
                }
            };
        });

        return this;
    }

    public DevKitBuilder ConfigureSettingsJson(Action<JsonSerializerOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(SettingsJson);
        return this;
    }

    public DevKitBuilder BindTheme(SettingDefinition<ThemeMode> definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ThemeSetting = definition;
        return this;
    }

    public DevKitBuilder BindBackdrop(SettingDefinition<Microsoft.UI.Reactor.Core.BackdropKind> definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        BackdropSetting = definition;
        return this;
    }

    public DevKitBuilder BindLocale(SettingDefinition<string> definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        LocaleSetting = definition;
        return this;
    }

    public DevKitBuilder AddTranslations(string locale, IReadOnlyDictionary<string, string> entries, string? scope = null)
    {
        _translations.AddRange(locale, entries, scope);
        return this;
    }

    public DevKitBuilder OnActivated(Action<AppActivation, IServiceProvider> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        ActivationCallbacks.Add(callback);
        return this;
    }

    public DevKitBuilder MapActivation(Func<AppActivation, Route?> routeMapper)
    {
        ArgumentNullException.ThrowIfNull(routeMapper);
        ActivationRoutes.Add(routeMapper);
        return this;
    }

    public void AddModuleCatalog(Action<IServiceCollection, IDevKitEnvironment> register) =>
        _moduleCatalogs.Add(register ?? throw new ArgumentNullException(nameof(register)));

    public void AddRouteCatalog(Action<RouteTable, RouteFactory> register) =>
        _routeCatalogs.Add(register ?? throw new ArgumentNullException(nameof(register)));

    public void AddSettingsCatalog(Action<IServiceCollection> register) =>
        _settingsCatalogs.Add(register ?? throw new ArgumentNullException(nameof(register)));
}
