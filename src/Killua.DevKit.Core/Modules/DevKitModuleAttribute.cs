using Microsoft.Extensions.DependencyInjection;

namespace Killua.DevKit.Modules;

/// <summary>Marks a type as a DevKit module. Modules are discovered at compile time and configured before the service provider is built.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class DevKitModuleAttribute : Attribute
{
    /// <summary>Modules run in ascending order.</summary>
    public int Order { get; init; }
}

/// <summary>Emitted by the generator so other compilations can find this assembly's catalogs without reflection.</summary>
[AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = false)]
public sealed class DevKitGeneratedNamespaceAttribute(string @namespace) : Attribute
{
    public string Namespace { get; } = @namespace;
}

/// <summary>A unit of framework wiring contributed by an assembly. Implementations must have a public parameterless constructor.</summary>
public interface IDevKitModule
{
    void ConfigureServices(IServiceCollection services, IDevKitEnvironment environment);
}
