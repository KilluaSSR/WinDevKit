namespace Killua.DevKit.Reactor.Hosting;

/// <summary>
/// Collects generated registration callbacks. Each app assembly's generated module initializer registers its catalogs here
/// before <c>DevKitApp.Run</c> executes, so no central manifest or reflection is required.
/// </summary>
public static class DevKitComposition
{
    private static readonly List<Action<DevKitBuilder>> s_configure = [];
    private static readonly Lock s_gate = new();

    public static void Register(Action<DevKitBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        lock (s_gate)
        {
            s_configure.Add(configure);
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

