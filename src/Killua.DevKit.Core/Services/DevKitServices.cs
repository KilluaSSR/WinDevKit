using Microsoft.Extensions.DependencyInjection;

namespace Killua.DevKit.Services;

public static class DevKitServices
{
    private static IServiceProvider? _provider;

    public static bool IsInitialized => Volatile.Read(ref _provider) is not null;

    public static IServiceProvider Provider =>
        Volatile.Read(ref _provider)
        ?? throw new InvalidOperationException("DevKit has not been started.");

    internal static void Initialize(IServiceProvider provider) =>
        Volatile.Write(ref _provider, provider);

    internal static void Reset(IServiceProvider provider) =>
        Interlocked.CompareExchange(ref _provider, null, provider);

    public static T GetRequiredService<T>() where T : notnull => Provider.GetRequiredService<T>();

    public static T? GetService<T>() => Provider.GetService<T>();

    public static object? GetService(Type serviceType) => Provider.GetService(serviceType);
}
