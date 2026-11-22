using Killua.DevKit.Logging;
using Killua.DevKit.Modules;
using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Diagnostics;
using Killua.DevKit.Reactor.Navigation;
using Killua.DevKit.Reactor.Persistence;
using Killua.DevKit.Reactor.Platform;
using Killua.DevKit.Reactor.Settings;
using Killua.DevKit.Reactor.Theming;
using Killua.DevKit.Services;
using Killua.DevKit.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Reactor.Hosting;

/// <summary>Internal composition root. User code calls <see cref="DevKitApp.Run{TShell}"/> instead.</summary>
internal static class DevKitHost
{
    public static void Run<TShell>(DevKitOptions options, Action<DevKitBuilder>? configure = null)
        where TShell : Component, new()
    {
        ArgumentNullException.ThrowIfNull(options);

        var builder = new DevKitBuilder(typeof(TShell).Assembly);
        configure?.Invoke(builder);
        DevKitComposition.Apply(builder);

        var environment = new DevKitEnvironment
        {
            AppId = options.AppId,
            AppName = options.Title ?? options.AppId,
            Version = builder.EntryAssembly.GetName().Version ?? new Version(0, 1, 0),
            DataDirectory = options.DataDirectory ?? DevKitEnvironment.GetDefaultDataDirectory(options.AppId),
            IsPackaged = PackageIdentity.IsPackaged
        };

        var services = builder.Services;
        var logStore = new InMemoryLogStore();
        services.AddSingleton<ILogStore>(logStore);
        services.AddLogging(logging =>
        {
            logging
                .AddDebug()
                .AddProvider(logStore)
                .SetMinimumLevel(options.MinimumLogLevel);

            if (options.EnableFileLogging)
            {
                logging.AddProvider(new FileLoggerProvider(Path.Combine(environment.DataDirectory, "logs")));
            }
        });

        // Host context has runtime values and cannot be attribute-generated.
        services.AddSingleton(options);
        services.AddSingleton<IDevKitEnvironment>(environment);
        services.AddSingleton(environment);
        services.AddSingleton(builder.SettingsJson);

        if (environment.IsPackaged)
        {
            services.AddSingleton<ISettingsBackend, ApplicationDataSettingsBackend>();
        }
        else
        {
            services.AddSingleton<ISettingsBackend>(provider => new JsonFileSettingsBackend(
                Path.Combine(environment.DataDirectory, "settings.json"),
                provider.GetService<ILogger<JsonFileSettingsBackend>>()));
        }

        services.AddSingleton<ISettingsStore, SettingsStore>();

        var theme = new ThemeService(options.Theme, options.Backdrop);
        services.AddSingleton(theme);
        services.AddSingleton<IThemeService>(theme);

        var routes = new RouteTable();
        var factory = new RouteFactory();
        foreach (var catalog in builder.RouteCatalogs)
        {
            catalog(routes, factory);
        }

        services.AddSingleton(routes);
        services.AddSingleton(factory);
        services.AddSingleton<INavigationService, NavigationService>();

        foreach (var catalog in builder.ModuleCatalogs)
        {
            catalog(services, environment);
        }

        foreach (var catalog in builder.SettingsCatalogs)
        {
            catalog(services);
        }

        var provider = services.BuildServiceProvider();
        DevKitServices.Initialize(provider);

        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Killua.DevKit");
        DevKitLog.Starting(
            logger,
            environment.AppId,
            environment.Version,
            environment.IsPackaged,
            environment.DataDirectory,
            routes.Routes.Count,
            routes.NavItems.Count);

        var store = provider.GetRequiredService<ISettingsStore>();
        store.LoadAsync().AsTask().GetAwaiter().GetResult();

        foreach (var binding in builder.SettingBindings)
        {
            binding(store);
        }

        if (builder.ThemeSetting is { } themeSetting)
        {
            theme.SetMode(store.Get(themeSetting));
            store.Changed += (_, args) =>
            {
                if (string.Equals(args.Key, themeSetting.Key, StringComparison.Ordinal))
                {
                    theme.SetMode(store.Get(themeSetting));
                }
            };
        }

        if (options.HandleUnhandledExceptions)
        {
            HookUnhandledExceptions(provider, store);
        }

        try
        {
            var windowSpec = new WindowSpec
            {
                Title = options.Title ?? options.AppId,
                Width = options.Width,
                Height = options.Height,
                MinWidth = options.MinWidth,
                MinHeight = options.MinHeight,
                StartPosition = WindowStartPosition.CenterOnPrimary,
                ExtendsContentIntoTitleBar = true
            };

            if (options.PersistWindowPlacement)
            {
                ReactorApp.WindowPersistenceStore = new FileWindowPersistenceStore(
                    Path.Combine(environment.DataDirectory, "windows"));
                windowSpec = windowSpec.WithPersistence(options.AppId, WindowStartPosition.CenterOnPrimary);
            }

            ReactorApp.Run<DevKitRoot<TShell>>(windowSpec, static _ => { });
        }
        finally
        {
            DevKitLog.Stopping(logger, environment.AppId);
            store.FlushAsync().AsTask().GetAwaiter().GetResult();
            provider.Dispose();
        }
    }

    private static void HookUnhandledExceptions(IServiceProvider provider, ISettingsStore store)
    {
        var logger = provider.GetService<ILoggerFactory>()?.CreateLogger("Killua.DevKit");

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            logger?.LogCritical(args.ExceptionObject as Exception, "Unhandled domain exception");
            Flush(store);
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            logger?.LogError(args.Exception, "Unobserved task exception");
            args.SetObserved();
        };
    }

    private static void Flush(ISettingsStore store)
    {
        try
        {
            store.FlushAsync().AsTask().GetAwaiter().GetResult();
        }
        catch
        {
            // Best effort while crashing.
        }
    }
}
