using CommunityToolkit.Mvvm.ComponentModel;
using Killua.DevKit.Navigation;

namespace Killua.DevKit.Mvvm;

/// <summary>
/// Lifecycle and cancellation plumbing shared by all DevKit view models. This type intentionally has no UI state:
/// screen state belongs to the generic <see cref="DevKitViewModelBase{TState}"/> variants.
/// </summary>
public abstract class DevKitViewModelBase : ObservableObject, INavigationAware
{
    private CancellationTokenSource? _lifetime;

    protected CancellationToken LifetimeToken => (_lifetime ??= new CancellationTokenSource()).Token;

    public CancellationToken Lifetime => LifetimeToken;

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
        _lifetime?.Cancel();
        _lifetime?.Dispose();
        _lifetime = null;
    }

    /// <summary>Runs work with screen-lifetime cancellation. Exceptions are routed to <see cref="OnError"/>.</summary>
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

/// <summary>
/// View model whose <see cref="UiState"/> is the complete immutable description of everything the screen renders.
/// Mutate it through <see cref="SetState(TState)"/> or <see cref="UpdateState"/>.
/// </summary>
public abstract class DevKitViewModelBase<TState> : DevKitViewModelBase
    where TState : notnull
{
    private readonly StateObservable<TState> _stateChanges;

    protected DevKitViewModelBase(TState initialState)
    {
        UiState = initialState;
        _stateChanges = new StateObservable<TState>(() => UiState);
    }

    public TState UiState { get; private set; }

    /// <summary>Replays the current state, then every change. Use <see cref="Subscribe"/> for a simple callback.</summary>
    public IObservable<TState> StateChanges => _stateChanges;

    public IDisposable Subscribe(Action<TState> onState)
    {
        ArgumentNullException.ThrowIfNull(onState);
        return _stateChanges.Subscribe(new ActionObserver<TState>(onState));
    }

    /// <summary>
    /// Observes one slice of <see cref="UiState"/>: fires immediately with the current value, then only when the selected
    /// value changes. Use a tuple selector to observe several fields at once.
    /// </summary>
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

    protected void SetState(TState state)
    {
        if (EqualityComparer<TState>.Default.Equals(UiState, state))
        {
            return;
        }

        var previous = UiState;
        UiState = state;
        OnPropertyChanged(nameof(UiState));
        _stateChanges.Publish(state);
        OnStateChanged(previous, state);
    }

    protected void UpdateState(Func<TState, TState> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        SetState(update(UiState));
    }

    protected virtual void OnStateChanged(TState previous, TState current)
    {
    }
}
