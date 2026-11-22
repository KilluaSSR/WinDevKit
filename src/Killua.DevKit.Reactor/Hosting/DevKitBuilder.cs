using System.Reflection;
using System.Text.Json;
using Killua.DevKit.Modules;
using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Navigation;
using Killua.DevKit.Reactor.Theming;
using Killua.DevKit.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Killua.DevKit.Reactor.Hosting;

/// <summary>Advanced configuration hook. The common options live on <see cref="DevKitOptions"/>.</summary>
public sealed class DevKitBuilder(Assembly entryAssembly)
{
    private readonly List<Action<IServiceCollection, IDevKitEnvironment>> _moduleCatalogs = [];
    private readonly List<Action<RouteTable, RouteFactory>> _routeCatalogs = [];
    private readonly List<Action<IServiceCollection>> _settingsCatalogs = [];

    public Assembly EntryAssembly { get; } = entryAssembly;

    public IServiceCollection Services { get; } = new ServiceCollection().AddLogging();

    public JsonSerializerOptions SettingsJson { get; } = new(JsonSerializerDefaults.Web);

    internal IReadOnlyList<Action<IServiceCollection, IDevKitEnvironment>> ModuleCatalogs => _moduleCatalogs;

    internal IReadOnlyList<Action<RouteTable, RouteFactory>> RouteCatalogs => _routeCatalogs;

    internal IReadOnlyList<Action<IServiceCollection>> SettingsCatalogs => _settingsCatalogs;

    internal SettingDefinition<ThemeMode>? ThemeSetting { get; private set; }

    internal List<Action<ISettingsStore>> SettingBindings { get; } = [];

    /// <summary>Applies a persisted setting to a service immediately and again whenever it changes.</summary>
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

    /// <summary>Keeps <see cref="IThemeService"/> in sync with a persisted theme setting.</summary>
    public DevKitBuilder BindTheme(SettingDefinition<ThemeMode> definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ThemeSetting = definition;
        return this;
    }

    public void AddModuleCatalog(Action<IServiceCollection, IDevKitEnvironment> register) =>
        _moduleCatalogs.Add(register ?? throw new ArgumentNullException(nameof(register)));

    public void AddRouteCatalog(Action<RouteTable, RouteFactory> register) =>
        _routeCatalogs.Add(register ?? throw new ArgumentNullException(nameof(register)));

    public void AddSettingsCatalog(Action<IServiceCollection> register) =>
        _settingsCatalogs.Add(register ?? throw new ArgumentNullException(nameof(register)));
}

