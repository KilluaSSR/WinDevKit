using System.Diagnostics.CodeAnalysis;

namespace Killua.DevKit.State;

public enum DataStatus
{
    Idle,
    Loading,
    Ready,
    Empty,
    Faulted
}

[SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Factories read naturally on the closed type.")]
public readonly record struct DataState<T>(DataStatus Status, T? Value, Exception? Error)
{
    public bool HasValue => Status == DataStatus.Ready || Value is not null;

    public bool IsLoading => Status == DataStatus.Loading;

    public bool IsReady => Status == DataStatus.Ready;

    public bool IsEmpty => Status == DataStatus.Empty;

    public bool IsFaulted => Status == DataStatus.Faulted;

    public static DataState<T> Idle => new(DataStatus.Idle, default, null);

    public static DataState<T> Loading(T? previous = default) => new(DataStatus.Loading, previous, null);

    public static DataState<T> Ready(T value) => new(DataStatus.Ready, value, null);

    public static DataState<T> Empty(T? previous = default) => new(DataStatus.Empty, previous, null);

    public static DataState<T> Faulted(Exception error, T? previous = default)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new DataState<T>(DataStatus.Faulted, previous, error);
    }
}

public static class DataStateExtensions
{
    public static DataState<TResult> Map<T, TResult>(this DataState<T> state, Func<T, TResult> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return state.Status switch
        {
            DataStatus.Ready => DataState<TResult>.Ready(map(state.Value!)),
            DataStatus.Loading => DataState<TResult>.Loading(MapPrevious(state.Value, map)),
            DataStatus.Faulted => DataState<TResult>.Faulted(
                state.Error ?? new InvalidOperationException("Faulted state has no error."),
                MapPrevious(state.Value, map)),
            DataStatus.Empty => DataState<TResult>.Empty(MapPrevious(state.Value, map)),
            _ => DataState<TResult>.Idle
        };
    }

    private static TResult? MapPrevious<T, TResult>(T? previous, Func<T, TResult> map) =>
        previous is { } value ? map(value) : default;
}
