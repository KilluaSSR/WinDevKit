using System.Diagnostics.CodeAnalysis;
using Killua.DevKit.Lifecycle;
using Killua.DevKit.Localization;
using Killua.DevKit.Logging;
using Killua.DevKit.Modules;
using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Diagnostics;
using Killua.DevKit.Reactor.Lifecycle;
using Killua.DevKit.Reactor.Localization;
using Killua.DevKit.Reactor.Navigation;
using Killua.DevKit.Reactor.Persistence;
using Killua.DevKit.Reactor.Platform;
using Killua.DevKit.Reactor.Settings;
using Killua.DevKit.Reactor.Theming;
using Killua.DevKit.Services;
using Killua.DevKit.Settings;
using Killua.DevKit.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Reactor.Localization;
using Microsoft.UI.Xaml;

namespace Killua.DevKit.Reactor.Hosting;

internal static class DevKitHost
{
    public static void Run<TShell>(DevKitOptions options, Action<DevKitBuilder>? configure = null)
        where TShell : Component, new()
    {
        ArgumentNullException.ThrowIfNull(options);

        using var coordinator = new WindowsAppLifecycleCoordinator();
        AppActivation initialActivation;

        if (options.SingleInstance)
        {
            var instanceKey = string.IsNullOrWhiteSpace(options.SingleInstanceKey)
                ? options.AppId
                : options.SingleInstanceKey;

            if (!coordinator.TryInitializeSingleInstance(instanceKey, out initialActivation))
            {
                return;
            }
        }
        else
        {
            initialActivation = WindowsAppLifecycleCoordinator.CaptureCurrentActivation(isRedirected: false);
        }

        var session = BuildSession(typeof(TShell).Assembly, options, configure, initialActivation);
        Task.Run(session.StartAsync).GetAwaiter().GetResult();

        using var exceptions = options.HandleUnhandledExceptions
            ? new ExceptionSubscription(session.Logger, session.Store, options.RecoverFromUnhandledUiExceptions)
            : null;

        ReactorApp.AppLogger = session.Logger;
        coordinator.OnRedirected(session.HandleRedirectedActivation);

        try
        {
            var windowSpec = new WindowSpec
            {
                Title = session.ResolveWindowTitle(),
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
                    Path.Combine(session.Environment.DataDirectory, "windows"));
                windowSpec = windowSpec.WithPersistence(options.AppId, WindowStartPosition.CenterOnPrimary);
            }

            ReactorApp.Run<DevKitRoot<TShell>>(
                windowSpec,
                host =>
                {
                    exceptions?.AttachXamlApplication();
                    session.Lifecycle.NotifyWindowActivation(true);
                    host.Window.Activated += (_, args) =>
                        session.Lifecycle.NotifyWindowActivation(
                            args.WindowActivationState != WindowActivationState.Deactivated);
                });
        }
        finally
        {
            ReactorApp.AppLogger = null;
            Task.Run(session.StopAsync).GetAwaiter().GetResult();
        }
    }

    internal static HostSession BuildSession(
        System.Reflection.Assembly entryAssembly,
        DevKitOptions options,
        Action<DevKitBuilder>? configure,
        AppActivation initialActivation,
        bool applyComposition = true,
        ISettingsBackend? settingsBackendOverride = null)
    {
        var builder = new DevKitBuilder(entryAssembly);
        if (applyComposition)
        {
            DevKitComposition.Apply(builder);
        }

        configure?.Invoke(builder);

        var environment = new DevKitEnvironment
        {
            AppId = options.AppId,
            AppName = options.Title ?? options.AppId,
            Version = builder.EntryAssembly.GetName().Version ?? new Version(0, 1, 0),
            DataDirectory = options.DataDirectory ?? DevKitEnvironment.GetDefaultDataDirectory(options.AppId),
            IsPackaged = PackageIdentity.IsPackaged
        };

        var services = builder.Services;
        var dispatcher = new ReactorUiDispatcher();
        services.AddSingleton<IUiDispatcher>(dispatcher);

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
                logging.Services.AddSingleton<ILoggerProvider>(_ =>
                    new FileLoggerProvider(Path.Combine(environment.DataDirectory, "logs")));
            }
        });

        services.AddSingleton(options);
        services.AddSingleton<IDevKitEnvironment>(environment);
        services.AddSingleton(environment);
        services.AddSingleton(builder.SettingsJson);

        if (settingsBackendOverride is not null)
        {
            services.AddSingleton(settingsBackendOverride);
        }
        else if (environment.IsPackaged)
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

        var lifecycle = new AppLifecycleService(initialActivation, options.SingleInstance);
        lifecycle.AttachDispatcher(dispatcher);
        services.AddSingleton(lifecycle);
        services.AddSingleton<IAppLifecycle>(lifecycle);

        services.AddSingleton<ITranslationSource>(new ReswTranslationSource(options.StringsDirectory));
        services.AddSingleton<ITranslationSource>(new JsonTranslationSource(options.StringsDirectory));
        services.AddSingleton<ITranslationSource>(builder.Translations);

        services.AddSingleton<LocalizationService>(provider =>
            new LocalizationService(
                provider.GetServices<ITranslationSource>(),
                options.DefaultLocale,
                options.Locale,
                provider.GetRequiredService<IUiDispatcher>()));
        services.AddSingleton<ILocalizationService>(static provider => provider.GetRequiredService<LocalizationService>());
        services.AddSingleton<IStringResourceProvider, DevKitStringResourceProvider>();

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

        var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });
        DevKitServices.Initialize(provider);

        return new HostSession(provider, builder, options, environment, routes, theme, lifecycle);
    }

    internal sealed class HostSession
    {
        private readonly ServiceProvider _provider;
        private readonly DevKitBuilder _builder;
        private readonly DevKitOptions _options;
        private readonly RouteTable _routes;
        private readonly ThemeService _theme;
        private int _stopped;

        public HostSession(
            ServiceProvider provider,
            DevKitBuilder builder,
            DevKitOptions options,
            DevKitEnvironment environment,
            RouteTable routes,
            ThemeService theme,
            AppLifecycleService lifecycle)
        {
            _provider = provider;
            _builder = builder;
            _options = options;
            Environment = environment;
            _routes = routes;
            _theme = theme;
            Lifecycle = lifecycle;
            Store = provider.GetRequiredService<ISettingsStore>();
            Localization = provider.GetRequiredService<ILocalizationService>();
            Navigation = provider.GetRequiredService<INavigationService>();
            Logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Killua.DevKit");
        }

        public ServiceProvider Provider => _provider;

        public DevKitEnvironment Environment { get; }

        public AppLifecycleService Lifecycle { get; }

        public ISettingsStore Store { get; }

        public ILocalizationService Localization { get; }

        public INavigationService Navigation { get; }

        public ILogger Logger { get; }

        public string ResolveWindowTitle() =>
            _options.TitleKey is { Length: > 0 } key
                ? Localization.GetString(key, _options.Title ?? _options.AppId)
                : _options.Title ?? _options.AppId;

        [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
        public async Task StartAsync()
        {
            await Store.LoadAsync().ConfigureAwait(false);

            foreach (var binding in _builder.SettingBindings)
            {
                binding(Store);
            }

            if (_builder.ThemeSetting is { } themeSetting)
            {
                _theme.SetMode(Store.Get(themeSetting));
                Store.Changed += (_, args) =>
                {
                    if (string.Equals(args.Key, themeSetting.Key, StringComparison.Ordinal))
                    {
                        _theme.SetMode(Store.Get(themeSetting));
                    }
                };
            }

            if (_builder.BackdropSetting is { } backdropSetting)
            {
                _theme.SetBackdrop(Store.Get(backdropSetting));
                Store.Changed += (_, args) =>
                {
                    if (string.Equals(args.Key, backdropSetting.Key, StringComparison.Ordinal))
                    {
                        _theme.SetBackdrop(Store.Get(backdropSetting));
                    }
                };
            }

            if (_builder.LocaleSetting is { } localeSetting)
            {
                Localization.SetLocale(Store.Get(localeSetting));
                Store.Changed += (_, args) =>
                {
                    if (string.Equals(args.Key, localeSetting.Key, StringComparison.Ordinal))
                    {
                        Localization.SetLocale(Store.Get(localeSetting));
                    }
                };
            }

            DevKitLog.Starting(
                Logger,
                Environment.AppId,
                Environment.Version,
                Environment.IsPackaged,
                Localization.Locale,
                Environment.DataDirectory,
                _routes.Routes.Count,
                _routes.NavItems.Count);

            foreach (var handler in _provider.GetServices<IAppLifecycleHandler>())
            {
                try
                {
                    await handler.OnStartingAsync(Lifecycle.InitialActivation, Lifecycle.StoppingToken).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    DevKitLog.LifecycleHandlerFailed(Logger, exception, handler.GetType().Name, "startup");
                }
            }

            ApplyActivationCallbacksAndRoutes(Lifecycle.InitialActivation);
        }

        public void HandleRedirectedActivation(AppActivation activation)
        {
            Lifecycle.NotifyActivated(activation);
            _ = DispatchActivatedHandlersAsync(activation);
            ApplyActivationCallbacksAndRoutes(activation);
        }

        [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
        public async Task StopAsync()
        {
            if (Interlocked.Exchange(ref _stopped, 1) != 0)
            {
                return;
            }

            DevKitLog.Stopping(Logger, Environment.AppId);
            Lifecycle.NotifyStopping();

            foreach (var handler in _provider.GetServices<IAppLifecycleHandler>())
            {
                try
                {
                    await handler.OnStoppingAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    DevKitLog.LifecycleHandlerFailed(Logger, exception, handler.GetType().Name, "shutdown");
                }
            }

            try
            {
                await Store.FlushAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                Logger.LogError(exception, "Settings flush on shutdown failed.");
            }

            DevKitServices.Reset(_provider);
            await _provider.DisposeAsync().ConfigureAwait(false);
        }

        [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
        private async Task DispatchActivatedHandlersAsync(AppActivation activation)
        {
            foreach (var handler in _provider.GetServices<IAppLifecycleHandler>())
            {
                try
                {
                    await handler.OnActivatedAsync(activation, Lifecycle.StoppingToken).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    DevKitLog.LifecycleHandlerFailed(Logger, exception, handler.GetType().Name, "activation");
                }
            }
        }

        [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
        private void ApplyActivationCallbacksAndRoutes(AppActivation activation)
        {
            foreach (var mapper in _builder.ActivationRoutes)
            {
                try
                {
                    if (mapper(activation) is { } route && !string.IsNullOrWhiteSpace(route.Name))
                    {
                        Navigation.Navigate(route);
                        break;
                    }
                }
                catch (Exception exception)
                {
                    Logger.LogError(exception, "Activation route mapper failed.");
                }
            }

            foreach (var callback in _builder.ActivationCallbacks)
            {
                try
                {
                    callback(activation, _provider);
                }
                catch (Exception exception)
                {
                    Logger.LogError(exception, "Activation callback failed.");
                }
            }
        }
    }

    private sealed class ExceptionSubscription : IDisposable
    {
        private readonly ILogger _logger;
        private readonly ISettingsStore _store;
        private readonly bool _recoverUi;
        private readonly Func<Exception, bool>? _previousReactorHandler;
        private Application? _xamlApp;
        private Exception? _lastLogged;
        private bool _disposed;

        public ExceptionSubscription(ILogger logger, ISettingsStore store, bool recoverUi)
        {
            _logger = logger;
            _store = store;
            _recoverUi = recoverUi;
            _previousReactorHandler = ReactorApplication.OnUnhandledException;

            ReactorApplication.OnUnhandledException = OnReactorUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        }

        public void AttachXamlApplication()
        {
            if (_disposed || _xamlApp is not null || Application.Current is not { } app)
            {
                return;
            }

            _xamlApp = app;
            _xamlApp.UnhandledException += OnXamlUnhandledException;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (ReactorApplication.OnUnhandledException == OnReactorUnhandledException)
            {
                ReactorApplication.OnUnhandledException = _previousReactorHandler;
            }

            AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandledException;
            TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;

            if (_xamlApp is not null)
            {
                _xamlApp.UnhandledException -= OnXamlUnhandledException;
                _xamlApp = null;
            }
        }

        private bool OnReactorUnhandledException(Exception exception)
        {
            RecordAndFlush(exception, "Unhandled UI/render exception");
            return _previousReactorHandler?.Invoke(exception) ?? _recoverUi;
        }

        private void OnXamlUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs args)
        {
            RecordAndFlush(args.Exception, "Unhandled XAML exception");
            if (_recoverUi)
            {
                args.Handled = true;
            }
        }

        private void OnDomainUnhandledException(object sender, System.UnhandledExceptionEventArgs args) =>
            RecordAndFlush(args.ExceptionObject as Exception, "Unhandled domain exception");

        private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args)
        {
            _logger.LogError(args.Exception, "Unobserved task exception");
            args.SetObserved();
        }

        [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
        private void RecordAndFlush(Exception? exception, string message)
        {
            if (exception is not null && ReferenceEquals(Interlocked.Exchange(ref _lastLogged, exception), exception))
            {
                return;
            }

            DevKitLog.UnhandledException(_logger, exception, message);

            try
            {
                Task.Run(() => _store.FlushAsync().AsTask()).GetAwaiter().GetResult();
            }
            catch (Exception)
            {
            }
        }
    }
}
