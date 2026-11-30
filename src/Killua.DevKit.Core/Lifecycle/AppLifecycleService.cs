using CommunityToolkit.Mvvm.ComponentModel;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Threading;

namespace Killua.DevKit.Lifecycle;

public sealed class AppLifecycleService : ObservableObject, IAppLifecycle, IDisposable
{
    private readonly CancellationTokenSource _stopping = new();
    private readonly StateObservable<AppActivation> _activations;
    private readonly Lock _gate = new();
    private AppActivation _latest;
    private IUiDispatcher? _dispatcher;
    private bool _isWindowActive;
    private bool _disposed;

    public AppLifecycleService(AppActivation? initialActivation = null, bool isSingleInstance = false)
    {
        InitialActivation = initialActivation ?? AppActivation.FromCommandLine();
        _latest = InitialActivation;
        IsSingleInstance = isSingleInstance;
        _activations = new StateObservable<AppActivation>(() => LatestActivation);
    }

    public AppActivation InitialActivation { get; }

    public AppActivation LatestActivation
    {
        get
        {
            lock (_gate)
            {
                return _latest;
            }
        }
    }

    public bool IsSingleInstance { get; }

    public bool IsWindowActive
    {
        get
        {
            lock (_gate)
            {
                return _isWindowActive;
            }
        }
    }

    public CancellationToken StoppingToken => _stopping.Token;

    public event EventHandler<AppActivation>? Activated;

    public event EventHandler<bool>? WindowActivationChanged;

    public event EventHandler? Stopping;

    public void AttachDispatcher(IUiDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        lock (_gate)
        {
            _dispatcher = dispatcher;
        }
    }

    public IDisposable SubscribeActivation(Action<AppActivation> handler, bool replayLatest = true)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var skipInitial = !replayLatest;
        return _activations.Subscribe(new ActionObserver<AppActivation>(activation =>
        {
            if (skipInitial)
            {
                skipInitial = false;
                return;
            }

            handler(activation);
        }));
    }

    public void NotifyActivated(AppActivation activation)
    {
        ArgumentNullException.ThrowIfNull(activation);

        IUiDispatcher? dispatcher;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _latest = activation;
            dispatcher = _dispatcher;
        }

        if (dispatcher is { HasThreadAccess: false })
        {
            dispatcher.TryEnqueue(() => RaiseActivated(activation));
            return;
        }

        RaiseActivated(activation);
    }

    public void NotifyWindowActivation(bool isActive)
    {
        IUiDispatcher? dispatcher;
        lock (_gate)
        {
            if (_disposed || _isWindowActive == isActive)
            {
                return;
            }

            _isWindowActive = isActive;
            dispatcher = _dispatcher;
        }

        if (dispatcher is { HasThreadAccess: false })
        {
            dispatcher.TryEnqueue(() => RaiseWindowActivation(isActive));
            return;
        }

        RaiseWindowActivation(isActive);
    }

    public void NotifyStopping()
    {
        IUiDispatcher? dispatcher;
        lock (_gate)
        {
            if (_disposed || _stopping.IsCancellationRequested)
            {
                return;
            }

            dispatcher = _dispatcher;
        }

        _stopping.Cancel();
        if (dispatcher is { HasThreadAccess: false })
        {
            dispatcher.TryEnqueue(() => OnPropertyChanged(nameof(StoppingToken)));
        }
        else
        {
            OnPropertyChanged(nameof(StoppingToken));
        }

        Stopping?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        if (!_stopping.IsCancellationRequested)
        {
            _stopping.Cancel();
        }

        _stopping.Dispose();
    }

    private void RaiseActivated(AppActivation activation)
    {
        OnPropertyChanged(nameof(LatestActivation));
        _activations.Publish(activation);
        Activated?.Invoke(this, activation);
    }

    private void RaiseWindowActivation(bool isActive)
    {
        OnPropertyChanged(nameof(IsWindowActive));
        WindowActivationChanged?.Invoke(this, isActive);
    }
}
