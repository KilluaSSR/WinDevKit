namespace Killua.DevKit.Mvvm;

/// <summary>
/// Minimal replay-one observable used by <see cref="DevKitViewModelBase{TState}"/>. It emits the current state on
/// subscribe and every subsequent state on the thread that changes it (normally the UI thread).
/// </summary>
internal sealed class StateObservable<T>(Func<T> current) : IObservable<T>
{
    private readonly List<IObserver<T>> _observers = [];
    private readonly Lock _gate = new();

    public IDisposable Subscribe(IObserver<T> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);

        T initial;
        lock (_gate)
        {
            _observers.Add(observer);
            initial = current();
        }

        observer.OnNext(initial);
        return new Subscription(this, observer);
    }

    public void Publish(T value)
    {
        IObserver<T>[] snapshot;
        lock (_gate)
        {
            snapshot = [.. _observers];
        }

        foreach (var observer in snapshot)
        {
            observer.OnNext(value);
        }
    }

    private void Remove(IObserver<T> observer)
    {
        lock (_gate)
        {
            _observers.Remove(observer);
        }
    }

    private sealed class Subscription(StateObservable<T> owner, IObserver<T> observer) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            owner.Remove(observer);
        }
    }
}

internal sealed class ActionObserver<T>(Action<T> onNext) : IObserver<T>
{
    public void OnCompleted()
    {
    }

    public void OnError(Exception error)
    {
    }

    public void OnNext(T value) => onNext(value);
}
