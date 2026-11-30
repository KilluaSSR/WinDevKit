namespace Killua.DevKit.Mvvm;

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

        List<Exception>? errors = null;
        foreach (var observer in snapshot)
        {
            try
            {
                observer.OnNext(value);
            }
            catch (Exception exception)
            {
                (errors ??= []).Add(exception);
            }
        }

        if (errors is { Count: > 0 })
        {
            throw errors.Count == 1 ? errors[0] : new AggregateException(errors);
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
