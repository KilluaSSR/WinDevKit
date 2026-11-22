using Microsoft.Extensions.DependencyInjection;

namespace Killua.DevKit.Modules;

/// <summary>
/// Registers a type with the DevKit service collection. View models deriving from
/// <c>Killua.DevKit.Mvvm.DevKitViewModelBase</c> are registered automatically and do not need this attribute.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class DevKitServiceAttribute(ServiceLifetime lifetime = ServiceLifetime.Singleton) : Attribute
{
    public ServiceLifetime Lifetime { get; } = lifetime;

    /// <summary>Optional abstraction to register. Defaults to the annotated type itself.</summary>
    public Type? ServiceType { get; init; }
}
