namespace Killua.DevKit.Gates;

/// <summary>A composable boolean policy. Use it instead of scattering raw flag checks across features.</summary>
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
    public static IGate And(this IGate left, IGate right) => new DelegateGate(() => left.IsOpen && right.IsOpen);

    public static IGate Or(this IGate left, IGate right) => new DelegateGate(() => left.IsOpen || right.IsOpen);

    public static IGate Not(this IGate gate) => new DelegateGate(() => !gate.IsOpen);
}
