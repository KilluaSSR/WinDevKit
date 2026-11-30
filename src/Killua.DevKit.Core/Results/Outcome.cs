using System.Diagnostics.CodeAnalysis;

namespace Killua.DevKit.Results;

[SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Factories read naturally on the closed type.")]
public readonly struct Outcome<T> : IEquatable<Outcome<T>>
{
    private static readonly InvalidOperationException s_uninitializedError =
        new("The outcome was not initialized.");

    private readonly T? _value;
    private readonly Exception? _error;
    private readonly bool _isSuccess;

    private Outcome(T? value, Exception? error, bool isSuccess)
    {
        _value = value;
        _error = error;
        _isSuccess = isSuccess;
    }

    public Exception? Error => _isSuccess ? null : (_error ?? s_uninitializedError);

    public bool IsSuccess => _isSuccess;

    public bool IsFailure => !_isSuccess;

    public T Value => _isSuccess
        ? _value!
        : throw new InvalidOperationException("The outcome does not contain a value.", Error);

    public static Outcome<T> Success(T value) => new(value, null, isSuccess: true);

    public static Outcome<T> Failure(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Outcome<T>(default, error, isSuccess: false);
    }

    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        if (_isSuccess)
        {
            value = _value!;
            return true;
        }

        value = default;
        return false;
    }

    public T GetValueOrDefault(T fallback) => _isSuccess ? _value! : fallback;

    public Outcome<TResult> Map<TResult>(Func<T, TResult> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return _isSuccess ? Outcome.Success(map(_value!)) : Outcome.Failure<TResult>(Error!);
    }

    public Outcome<TResult> Bind<TResult>(Func<T, Outcome<TResult>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);
        return _isSuccess ? bind(_value!) : Outcome.Failure<TResult>(Error!);
    }

    public void Match(Action<T> onSuccess, Action<Exception> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);
        if (_isSuccess)
        {
            onSuccess(_value!);
        }
        else
        {
            onFailure(Error!);
        }
    }

    public bool Equals(Outcome<T> other) =>
        _isSuccess == other._isSuccess &&
        (_isSuccess
            ? EqualityComparer<T?>.Default.Equals(_value, other._value)
            : EqualityComparer<Exception?>.Default.Equals(Error, other.Error));

    public override bool Equals(object? obj) => obj is Outcome<T> other && Equals(other);

    public override int GetHashCode() =>
        _isSuccess ? HashCode.Combine(true, _value) : HashCode.Combine(false, Error);

    public override string ToString() => _isSuccess ? $"Success({_value})" : $"Failure({Error?.Message})";

    public static bool operator ==(Outcome<T> left, Outcome<T> right) => left.Equals(right);

    public static bool operator !=(Outcome<T> left, Outcome<T> right) => !left.Equals(right);

    public static implicit operator Outcome<T>(T value) => Success(value);
}

public static class Outcome
{
    public static Outcome<T> Success<T>(T value) => Outcome<T>.Success(value);

    public static Outcome<T> Failure<T>(Exception error) => Outcome<T>.Failure(error);

    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    public static async Task<Outcome<T>> TryAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        try
        {
            return Success(await operation(cancellationToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Failure<T>(exception);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    public static async Task<Outcome<T>> TryAsync<T>(Func<Task<T>> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        try
        {
            return Success(await operation().ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Failure<T>(exception);
        }
    }
}
