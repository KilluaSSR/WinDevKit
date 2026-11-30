using CommunityToolkit.Mvvm.ComponentModel;
using Killua.DevKit.Navigation;
using Killua.DevKit.Threading;

namespace Killua.DevKit.Mvvm;

public abstract class DevKitViewModelBase : ObservableObject, INavigationAware
{
    private readonly Lock _lifetimeGate = new();
    private CancellationTokenSource? _lifetime;
    private IUiDispatcher? _dispatcher;

    protected CancellationToken LifetimeToken
    {
        get
        {
            lock (_lifetimeGate)
            {
                return (_lifetime ??= new CancellationTokenSource()).Token;
            }
        }
    }

    public CancellationToken Lifetime => LifetimeToken;

    internal IUiDispatcher? Dispatcher => Volatile.Read(ref _dispatcher);

    internal void AttachDispatcher(IUiDispatcher dispatcher) =>
        Volatile.Write(ref _dispatcher, dispatcher);

    public virtual bool CanNavigateFrom() => true;

    public virtual void OnNavigatedTo(object? parameter)
    {
    }

    public virtual void OnNavigatedFrom()
    {
    }

    public virtual ValueTask OnNavigatedToAsync(object? parameter, CancellationToken cancellationToken) =>
        ValueTask.CompletedTask;

    public void CancelLifetime()
    {
        CancellationTokenSource? current;
        lock (_lifetimeGate)
        {
            current = _lifetime;
            _lifetime = null;
        }

        current?.Cancel();
        current?.Dispose();
    }

    protected async Task RunAsync(Func<CancellationToken, Task> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        var token = LifetimeToken;
        try
        {
            await operation(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            OnError(exception);
        }
    }

    protected virtual void OnError(Exception exception)
    {
    }
}

public abstract class DevKitViewModelBase<TState> : DevKitViewModelBase
    where TState : notnull
{
    private readonly StateObservable<TState> _stateChanges;
    private readonly Lock _stateGate = new();
    private TState _uiState;

    protected DevKitViewModelBase(TState initialState)
    {
        _uiState = initialState;
        _stateChanges = new StateObservable<TState>(() => UiState);
    }

    public TState UiState
    {
        get
        {
            lock (_stateGate)
            {
                return _uiState;
            }
        }
    }

    public IObservable<TState> StateChanges => _stateChanges;

    public IDisposable Subscribe(Action<TState> onState)
    {
        ArgumentNullException.ThrowIfNull(onState);
        return _stateChanges.Subscribe(new ActionObserver<TState>(onState));
    }

    public IDisposable SelectSubscribe<TValue>(Func<TState, TValue> selector, Action<TValue> onChanged)
    {
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(onChanged);

        var gate = new Lock();
        var hasValue = false;
        var last = default(TValue);

        return _stateChanges.Subscribe(new ActionObserver<TState>(state =>
        {
            var value = selector(state);

            lock (gate)
            {
                if (hasValue && EqualityComparer<TValue>.Default.Equals(last!, value))
                {
                    return;
                }

                hasValue = true;
                last = value;
            }

            onChanged(value);
        }));
    }

    protected void SetState(TState state) => ApplyUpdate(_ => state);

    protected void UpdateState(Func<TState, TState> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        ApplyUpdate(update);
    }

    protected virtual void OnStateChanged(TState previous, TState current)
    {
    }

    private void ApplyUpdate(Func<TState, TState> update)
    {
        TState previous;
        TState next;

        lock (_stateGate)
        {
            previous = _uiState;
            next = update(previous);
            if (EqualityComparer<TState>.Default.Equals(previous, next))
            {
                return;
            }

            _uiState = next;
        }

        var dispatcher = Dispatcher;
        if (dispatcher is { HasThreadAccess: false })
        {
            dispatcher.TryEnqueue(() => NotifyStateChanged(previous, next));
            return;
        }

        NotifyStateChanged(previous, next);
    }

    private void NotifyStateChanged(TState previous, TState current)
    {
        OnPropertyChanged(nameof(UiState));
        _stateChanges.Publish(current);
        OnStateChanged(previous, current);
    }
}
