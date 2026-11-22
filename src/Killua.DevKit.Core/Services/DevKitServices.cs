using Microsoft.Extensions.DependencyInjection;

namespace Killua.DevKit.Services;

/// <summary>
/// Service provider access for types the XAML runtime constructs itself (pages, converters). Prefer constructor injection
/// everywhere else.
/// </summary>
public static class DevKitServices
{
    private static IServiceProvider? _provider;

    public static bool IsInitialized => _provider is not null;

    public static IServiceProvider Provider =>
        _provider ?? throw new InvalidOperationException("DevKit has not been started. Call StartDevKit before resolving services.");

    internal static void Initialize(IServiceProvider provider) => _provider = provider;

    public static T GetRequiredService<T>() where T : notnull => Provider.GetRequiredService<T>();

    public static T? GetService<T>() => Provider.GetService<T>();

    public static object? GetService(Type serviceType) => Provider.GetService(serviceType);
}
