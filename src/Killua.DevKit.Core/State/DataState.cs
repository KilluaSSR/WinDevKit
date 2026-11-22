namespace Killua.DevKit.State;

public enum DataStatus
{
    Idle,
    Loading,
    Ready,
    Empty,
    Faulted
}

/// <summary>UI-agnostic snapshot of a loadable value. Keeps the previous value while refreshing.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Factories read naturally on the closed type.")]
public readonly record struct DataState<T>(DataStatus Status, T? Value, Exception? Error)
{
    public bool HasValue => Status is DataStatus.Ready or DataStatus.Empty;

    public bool IsLoading => Status == DataStatus.Loading;

    public static DataState<T> Idle => new(DataStatus.Idle, default, null);

    public static DataState<T> Loading(T? previous = default) => new(DataStatus.Loading, previous, null);

    public static DataState<T> Ready(T value) => new(DataStatus.Ready, value, null);

    public static DataState<T> Empty(T? previous = default) => new(DataStatus.Empty, previous, null);

    public static DataState<T> Faulted(Exception error, T? previous = default) => new(DataStatus.Faulted, previous, error);
}

public static class DataStateExtensions
{
    public static DataState<TResult> Map<T, TResult>(this DataState<T> state, Func<T, TResult> map) =>
        state.Status switch
        {
            DataStatus.Ready when state.Value is { } value => DataState<TResult>.Ready(map(value)),
            DataStatus.Loading => DataState<TResult>.Loading(),
            DataStatus.Faulted => DataState<TResult>.Faulted(state.Error!),
            DataStatus.Empty => DataState<TResult>.Empty(),
            _ => DataState<TResult>.Idle
        };
}
