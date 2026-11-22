using System.ComponentModel;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Navigation;
using Killua.DevKit.Services;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Reactor.Navigation;
using Component = Microsoft.UI.Reactor.Core.Component;
using Element = Microsoft.UI.Reactor.Core.Element;

namespace Killua.DevKit.Reactor.Components;

/// <summary>
/// Base component that exposes the DevKit hooks. Components resolve services once per instance and re-render when an
/// observable model changes, which keeps CommunityToolkit view models usable without XAML bindings.
/// </summary>
public abstract class DevKitComponent : Component
{
    protected T UseService<T>()
        where T : notnull =>
        UseMemo(static () => DevKitServices.GetRequiredService<T>(), []);

    /// <summary>Subscribes to an <see cref="INotifyPropertyChanged"/> model and re-renders when it changes.</summary>
    protected T UseModel<T>(T model)
        where T : INotifyPropertyChanged =>
        UseObservable(model);

    protected Route UseRoute() => UseNavigation<Route>().CurrentRoute;

    protected T UseRouteArgs<T>()
    {
        var argument = UseRoute().Argument;
        return argument is T value
            ? value
            : throw new InvalidOperationException($"Route argument is not of type {typeof(T).Name}.");
    }

    /// <summary>Resolves a CommunityToolkit view model, re-renders on its changes and owns its navigation lifecycle.</summary>
    protected T UseViewModel<T>()
        where T : DevKitViewModelBase
    {
        var viewModel = UseService<T>();
        UseObservable(viewModel);
        var route = UseRoute();
        var active = UseRef(false);

        void Leave()
        {
            if (!active.Current)
            {
                return;
            }

            active.Current = false;
            viewModel.OnNavigatedFrom();
            viewModel.CancelLifetime();
        }

        UseEffect(
            () =>
            {
                active.Current = true;
                viewModel.OnNavigatedTo(route.Argument);
                _ = RunLifecycleAsync(viewModel, route.Argument);
                return Leave;
            },
            viewModel);

        // Cached pages stay mounted; this covers leaving them without unmounting.
        UseNavigationLifecycle(onNavigatedFrom: _ => Leave());

        return viewModel;
    }

    private static async Task RunLifecycleAsync(DevKitViewModelBase viewModel, object? argument)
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
            DevKitServices.GetService<ILoggerFactory>()?.CreateLogger(viewModel.GetType()).LogError(
                exception,
                "OnNavigatedToAsync failed for {ViewModel}",
                viewModel.GetType().Name);
        }
    }
}

