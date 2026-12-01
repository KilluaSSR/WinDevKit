namespace Killua.DevKit.Mvvm;

/// <summary>
/// Delegate-based subscription extensions for <see cref="IObservable{T}"/> streams exposed by DevKit services.
/// </summary>
public static class ObservableExtensions
{
    extension<T>(IObservable<T> source)
    {
        /// <summary>
        /// Subscribes an <paramref name="onNext"/> callback to the observable stream and returns the subscription handle.
        /// </summary>
        public IDisposable Subscribe(Action<T> onNext)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(onNext);
            return source.Subscribe(new ActionObserver<T>(onNext));
        }
    }
}
