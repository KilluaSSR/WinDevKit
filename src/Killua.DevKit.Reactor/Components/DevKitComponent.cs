using System.ComponentModel;
using Killua.DevKit.Lifecycle;
using Killua.DevKit.Localization;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Navigation;
using Killua.DevKit.Reactor.Hosting;
using Killua.DevKit.Services;
using Killua.DevKit.Settings;
using Killua.DevKit.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Reactor.Navigation;
using Component = Microsoft.UI.Reactor.Core.Component;

namespace Killua.DevKit.Reactor.Components;

public abstract class DevKitComponent : Component
{
    protected IServiceProvider UseServices() =>
        UseContext(DevKitContexts.Services) ?? DevKitServices.Provider;

    protected T UseService<T>()
        where T : notnull
    {
        var provider = UseServices();
        return UseMemo(() => provider.GetRequiredService<T>(), provider);
    }

    protected ILocalizationService UseLocalization()
    {
        var localization = UseService<ILocalizationService>();
        return UseObservable(localization);
    }

    protected IAppLifecycle UseAppLifecycle()
    {
        var lifecycle = UseService<IAppLifecycle>();
        return UseObservable(lifecycle);
    }

    protected T UseModel<T>(T model)
        where T : INotifyPropertyChanged =>
        UseObservable(model);

    /// <summary>
    /// Resolves a <see cref="DevKitSettings"/> singleton from DI and subscribes the component to its property changes.
    /// </summary>
    protected T UseSettings<T>()
        where T : DevKitSettings =>
        UseModel(UseService<T>());

    /// <summary>
    /// Subscribes to a standard <see cref="EventHandler"/> source and schedules a thread-safe component re-render when raised.
    /// </summary>
    protected void UseEvent(
        Action<EventHandler> subscribe,
        Action<EventHandler> unsubscribe,
        params object[] deps)
    {
        var provider = UseServices();
        var dispatcher = UseMemo(
            () => provider.GetService<IUiDispatcher>() ?? ImmediateUiDispatcher.Instance,
            provider);
        var (_, bump) = UseReducer(0);

        UseEffect(
            () =>
            {
                void Handler(object? _, EventArgs __)
                {
                    if (dispatcher.HasThreadAccess)
                    {
                        bump(static value => value + 1);
                    }
                    else
                    {
                        _ = dispatcher.TryEnqueue(() => bump(static value => value + 1));
                    }
                }

                subscribe(Handler);
                return () => unsubscribe(Handler);
            },
            deps);
    }

    protected Route UseRoute() => UseNavigation<Route>().CurrentRoute;

    protected Route? UseOptionalRoute()
    {
        var (_, bump) = UseReducer(0);
        var handle = UseContext(DevKitContexts.Navigation);
        UseEffect(
            () =>
            {
                if (handle is null)
                {
                    return static () => { };
                }

                void OnNavigated(NavigationEventArgs<Route> _) => bump(static value => value + 1);
                handle.Navigated += OnNavigated;
                return () => handle.Navigated -= OnNavigated;
            },
            handle);

        return handle?.CurrentRoute;
    }

    protected T UseRouteArgs<T>()
    {
        var argument = UseRoute().Argument;
        var cached = UseRef<(bool HasValue, T? Value)>((false, default));
        if (argument is T value)
        {
            cached.Current = (true, value);
            return value;
        }

        if (cached.Current.HasValue)
        {
            return cached.Current.Value!;
        }

        throw new InvalidOperationException($"Route argument is not of type {typeof(T).Name}.");
    }

    protected T UseViewModel<T>()
        where T : DevKitViewModelBase
    {
        var provider = UseServices();
        var viewModel = UseMemo(() => provider.GetRequiredService<T>(), provider);
        var dispatcher = UseMemo(
            () => provider.GetService<IUiDispatcher>() ?? ImmediateUiDispatcher.Instance,
            provider);
        viewModel.AttachDispatcher(dispatcher);
        UseObservable(viewModel);

        var maybeRoute = UseOptionalRoute();
        var route = maybeRoute ?? Route.None;
        var hasRouteContext = maybeRoute.HasValue;

        var ownRouteName = UseRef<string?>(null);
        if (hasRouteContext)
        {
            ownRouteName.Current ??= route.Name;
        }

        var active = UseRef(false);
        var activeRoute = UseRef(Route.None);

        void Leave()
        {
            if (!active.Current)
            {
                return;
            }

            active.Current = false;
            activeRoute.Current = Route.None;
            viewModel.OnNavigatedFrom();
            viewModel.CancelLifetime();
        }

        void Enter(Route target)
        {
            if (active.Current)
            {
                if (EqualityComparer<Route>.Default.Equals(activeRoute.Current, target))
                {
                    return;
                }

                Leave();
            }

            active.Current = true;
            activeRoute.Current = target;
            viewModel.OnNavigatedTo(target.Argument);
            _ = RunLifecycleAsync(provider, viewModel, target.Argument);
        }

        UseEffect(
            () =>
            {
                if (!hasRouteContext ||
                    string.Equals(route.Name, ownRouteName.Current, StringComparison.OrdinalIgnoreCase))
                {
                    Enter(route);
                }

                return Leave;
            },
            viewModel,
            route);

        UseNavigationLifecycle(
            onNavigatedTo: ctx =>
            {
                var target = ctx.Route is Route navigated ? navigated : route;
                ownRouteName.Current = target.Name;
                Enter(target);
            },
            onNavigatingFrom: ctx =>
            {
                if (!viewModel.CanNavigateFrom())
                {
                    ctx.Cancel();
                }
            },
            onNavigatedFrom: _ => Leave());

        return viewModel;
    }

    private static async Task RunLifecycleAsync(IServiceProvider provider, DevKitViewModelBase viewModel, object? argument)
    {
        try
        {
            await viewModel.OnNavigatedToAsync(argument, viewModel.Lifetime);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            provider.GetService<ILoggerFactory>()?.CreateLogger(viewModel.GetType()).LogError(
                exception,
                "OnNavigatedToAsync failed for {ViewModel}",
                viewModel.GetType().Name);
        }
    }
}
