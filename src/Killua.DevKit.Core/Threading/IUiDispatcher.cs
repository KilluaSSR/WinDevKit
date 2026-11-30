namespace Killua.DevKit.Threading;

public interface IUiDispatcher
{
    bool HasThreadAccess { get; }

    bool TryEnqueue(Action callback);
}

public sealed class ImmediateUiDispatcher : IUiDispatcher
{
    public static ImmediateUiDispatcher Instance { get; } = new();

    public bool HasThreadAccess => true;

    public bool TryEnqueue(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        callback();
        return true;
    }
}
