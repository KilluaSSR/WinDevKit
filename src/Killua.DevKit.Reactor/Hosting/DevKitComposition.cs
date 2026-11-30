namespace Killua.DevKit.Reactor.Hosting;

public static class DevKitComposition
{
    private static readonly List<Action<DevKitBuilder>> s_configure = [];
    private static readonly Lock s_gate = new();

    public static void Register(Action<DevKitBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        lock (s_gate)
        {
            if (!s_configure.Contains(configure))
            {
                s_configure.Add(configure);
            }
        }
    }

    internal static void Apply(DevKitBuilder builder)
    {
        Action<DevKitBuilder>[] pending;
        lock (s_gate)
        {
            pending = [.. s_configure];
        }

        foreach (var configure in pending)
        {
            configure(builder);
        }
    }
}
