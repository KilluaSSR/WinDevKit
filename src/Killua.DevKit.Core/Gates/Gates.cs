namespace Killua.DevKit.Gates;

public interface IGate
{
    bool IsOpen { get; }
}

public sealed class DelegateGate(Func<bool> predicate) : IGate
{
    private readonly Func<bool> _predicate = predicate ?? throw new ArgumentNullException(nameof(predicate));

    public bool IsOpen => _predicate();
}

public sealed class ConstantGate(bool isOpen) : IGate
{
    public static readonly ConstantGate Open = new(true);

    public static readonly ConstantGate Closed = new(false);

    public bool IsOpen { get; } = isOpen;
}

public static class GateExtensions
{
    public static IGate And(this IGate left, IGate right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new DelegateGate(() => left.IsOpen && right.IsOpen);
    }

    public static IGate Or(this IGate left, IGate right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new DelegateGate(() => left.IsOpen || right.IsOpen);
    }

    public static IGate Not(this IGate gate)
    {
        ArgumentNullException.ThrowIfNull(gate);
        return new DelegateGate(() => !gate.IsOpen);
    }
}
