using System.Diagnostics.CodeAnalysis;

namespace Killua.DevKit.Results;

/// <summary>
/// Result of an operation that may fail without throwing. Cancellation is never captured: it propagates to the caller.
/// </summary>
[SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Factories read naturally on the closed type.")]
public readonly struct Outcome<T> : IEquatable<Outcome<T>>
{
    private readonly T? _value;

    private Outcome(T? value, Exception? error)
    {
        _value = value;
        Error = error;
    }

    public Exception? Error { get; }

    public bool IsSuccess => Error is null;

    public bool IsFailure => !IsSuccess;

    /// <summary>Gets the value or throws when the outcome represents a failure.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("The outcome does not contain a value.", Error);

    public static Outcome<T> Success(T value) => new(value, null);

    public static Outcome<T> Failure(Exception error) =>
        new(default, error ?? throw new ArgumentNullException(nameof(error)));

    public bool TryGetValue([NotNullWhen(true)] out T? value)
    {
        value = _value;
        return IsSuccess;
    }

    public T GetValueOrDefault(T fallback) => IsSuccess ? _value! : fallback;

    public Outcome<TResult> Map<TResult>(Func<T, TResult> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return IsSuccess ? Outcome.Success(map(_value!)) : Outcome.Failure<TResult>(Error!);
    }

    public Outcome<TResult> Bind<TResult>(Func<T, Outcome<TResult>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);
        return IsSuccess ? bind(_value!) : Outcome.Failure<TResult>(Error!);
    }

    public void Match(Action<T> onSuccess, Action<Exception> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);
        if (IsSuccess)
        {
            onSuccess(_value!);
        }
        else
        {
            onFailure(Error!);
        }
    }

    public bool Equals(Outcome<T> other) =>
        EqualityComparer<Exception?>.Default.Equals(Error, other.Error) &&
        EqualityComparer<T?>.Default.Equals(_value, other._value);

    public override bool Equals(object? obj) => obj is Outcome<T> other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_value, Error);

    public override string ToString() => IsSuccess ? $"Success({_value})" : $"Failure({Error?.Message})";

    public static bool operator ==(Outcome<T> left, Outcome<T> right) => left.Equals(right);

    public static bool operator !=(Outcome<T> left, Outcome<T> right) => !left.Equals(right);

    public static implicit operator Outcome<T>(T value) => Success(value);
}

public static class Outcome
{
    public static Outcome<T> Success<T>(T value) => Outcome<T>.Success(value);

    public static Outcome<T> Failure<T>(Exception error) => Outcome<T>.Failure(error);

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

    public static async Task<Outcome<T>> TryAsync<T>(Func<Task<T>> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        try
        {
            return Success(await operation().ConfigureAwait(false));
        }
        catch (Exception exception)
        {
            return Failure<T>(exception);
        }
    }
}
