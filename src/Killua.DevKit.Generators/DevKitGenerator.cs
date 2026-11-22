using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Killua.DevKit.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class DevKitGenerator : IIncrementalGenerator
{
    private const string ModuleAttribute = "Killua.DevKit.Modules.DevKitModuleAttribute";
    private const string RouteAttributeName = "Killua.DevKit.Navigation.RouteAttribute";
    private const string SettingAttributeName = "Killua.DevKit.Settings.SettingAttribute";
    private const string ReactorComponentType = "Microsoft.UI.Reactor.Core.Component";

    private static readonly DiagnosticDescriptor ModuleShape = new(
        "DK1001",
        "Module must be instantiable",
        "'{0}' is marked [DevKitModule] but is abstract, generic, static, or has no public parameterless constructor",
        "DevKit.Modules",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor SettingShape = new(
        "DK1002",
        "Setting must be a partial property",
        "'{0}' is marked [Setting] but is not a partial, non-static property with a non-init setter",
        "DevKit.Settings",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor SettingOwner = new(
        "DK1003",
        "Setting owner must derive DevKitSettings",
        "'{0}' declares [Setting] members but does not derive from DevKitSettings",
        "DevKit.Settings",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor DuplicateRoute = new(
        "DK1004",
        "Duplicate route",
        "Route '{0}' is declared more than once; '{1}' is kept",
        "DevKit.Navigation",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor UnsupportedSettingType = new(
        "DK1007",
        "Unsupported setting default",
        "'{0}' has a default value that cannot be emitted; the setting will use default({1})",
        "DevKit.Settings",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor RouteNotComponent = new(
        "DK1008",
        "Route target must be a Reactor component",
        "'{0}' is marked [Route] but does not derive from Microsoft.UI.Reactor.Core.Component",
        "DevKit.Navigation",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor ServiceShape = new(
        "DK1009",
        "Service must be instantiable",
        "'{0}' is marked [DevKitService] but is abstract, static, generic, or has no public constructor",
        "DevKit.Modules",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var modules = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                ModuleAttribute,
                static (node, _) => node is ClassDeclarationSyntax,
                static (ctx, _) => ModuleModel.Create(ctx))
            .Where(static model => model is not null)
            .Select(static (model, _) => model!)
            .Collect();

        var routes = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                RouteAttributeName,
                static (node, _) => node is ClassDeclarationSyntax,
                static (ctx, _) => RouteModel.Create(ctx))
            .Where(static model => model is not null)
            .Select(static (model, _) => model!)
            .Collect();

        var settings = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                SettingAttributeName,
                static (node, _) => node is PropertyDeclarationSyntax,
                static (ctx, _) => SettingModel.Create(ctx))
            .Where(static model => model is not null)
            .Select(static (model, _) => model!)
            .Collect();

        var services = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax,
                static (ctx, _) => ServiceModel.Create(ctx))
            .Where(static model => model is not null)
            .Select(static (model, _) => model!)
            .Collect();

        var references = context.CompilationProvider.Select(static (compilation, _) => ReferencedCatalogs.Discover(compilation));
        var assemblyName = context.CompilationProvider.Select(static (compilation, _) => compilation.AssemblyName ?? "Assembly");
        var isApplication = context.CompilationProvider.Select(static (compilation, _) =>
            compilation.Options.OutputKind is OutputKind.ConsoleApplication or OutputKind.WindowsApplication);
        var rootNamespace = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
        {
            if (options.GlobalOptions.TryGetValue("build_property.DevKitNamespace", out var devKitNamespace) &&
                !string.IsNullOrWhiteSpace(devKitNamespace))
            {
                return devKitNamespace;
            }

            return options.GlobalOptions.TryGetValue("build_property.RootNamespace", out var root) ? root : string.Empty;
        });

        var input = modules.Combine(routes).Combine(settings).Combine(services).Combine(references).Combine(assemblyName).Combine(isApplication).Combine(rootNamespace);

        context.RegisterSourceOutput(input, static (production, data) =>
        {
            var (((((((moduleModels, routeModels), settingModels), serviceModels), referenced), assembly), application), root) = data;

            var hasCatalogs = !moduleModels.IsEmpty || !routeModels.IsEmpty || !settingModels.IsEmpty || !serviceModels.IsEmpty;
            EmitNamespaceAttribute(production, assembly, root, hasCatalogs);
            EmitModuleCatalog(production, assembly, root, moduleModels, serviceModels);
            EmitRouteCatalog(production, assembly, root, routeModels);
            EmitSettings(production, assembly, root, settingModels);

            if (application)
            {
                EmitModuleInitializer(
                    production,
                    assembly,
                    root,
                    moduleModels.Length + serviceModels.Length,
                    routeModels.Length,
                    settingModels.Length,
                    referenced);
            }
        });
    }

    private static void EmitNamespaceAttribute(
        SourceProductionContext context,
        string assemblyName,
        string rootNamespace,
        bool hasCatalogs)
    {
        if (!hasCatalogs)
        {
            return;
        }

        var source = new CodeWriter();
        source.Header();
        source.Line($"[assembly: global::Killua.DevKit.Modules.DevKitGeneratedNamespaceAttribute({Literals.String(RootNamespaceFor(rootNamespace, assemblyName))})]");
        context.AddSource($"GeneratedNamespace.{Names.Sanitize(assemblyName)}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static void EmitModuleCatalog(
        SourceProductionContext context,
        string assemblyName,
        string rootNamespace,
        ImmutableArray<ModuleModel> modules,
        ImmutableArray<ServiceModel> services)
    {
        if (modules.IsDefaultOrEmpty && services.IsDefaultOrEmpty)
        {
            return;
        }

        foreach (var invalid in modules.Where(static module => !module.IsValid))
        {
            context.ReportDiagnostic(Diagnostic.Create(ModuleShape, invalid.Location, invalid.TypeName));
        }

        foreach (var invalid in services.Where(static service => !service.IsValid))
        {
            context.ReportDiagnostic(Diagnostic.Create(ServiceShape, invalid.Location, invalid.TypeName));
        }

        var validModules = modules
            .Where(static module => module.IsValid)
            .OrderBy(static module => module.Order)
            .ThenBy(static module => module.TypeName, StringComparer.Ordinal)
            .ToImmutableArray();

        var validServices = services
            .Where(static service => service.IsValid)
            .GroupBy(static service => (service.TypeName, service.ServiceTypeName))
            .Select(static group => group.First())
            .OrderBy(static service => service.TypeName, StringComparer.Ordinal)
            .ToImmutableArray();

        var source = new CodeWriter();
        source.Header();
        source.Line("using Microsoft.Extensions.DependencyInjection;");
        source.OpenNamespace(ModulesNamespaceFor(rootNamespace, assemblyName));
        source.Line("/// <summary>Generated module and service catalog. Do not edit.</summary>");
        source.Line("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
        source.Line("public static class ModuleCatalog");
        source.OpenBlock();
        source.Line("public static void Register(");
        source.Indent();
        source.Line("global::Microsoft.Extensions.DependencyInjection.IServiceCollection services,");
        source.Line("global::Killua.DevKit.Modules.IDevKitEnvironment environment)");
        source.Unindent();
        source.OpenBlock();

        foreach (var module in validModules)
        {
            source.Line($"new {module.TypeName}().ConfigureServices(services, environment);");
        }

        foreach (var service in validServices)
        {
            source.Line(service.ServiceTypeName is null
                ? $"services.Add{service.Lifetime}<{service.TypeName}>();"
                : $"services.Add{service.Lifetime}<{service.ServiceTypeName}, {service.TypeName}>();");
        }

        source.CloseBlock();
        source.CloseBlock();
        source.CloseNamespace();

        context.AddSource($"ModuleCatalog.{Names.Sanitize(assemblyName)}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static void EmitRouteCatalog(
        SourceProductionContext context,
        string assemblyName,
        string rootNamespace,
        ImmutableArray<RouteModel> routes)
    {
        if (routes.IsDefaultOrEmpty)
        {
            return;
        }

        foreach (var invalid in routes.Where(static route => !route.DerivesFromComponent))
        {
            context.ReportDiagnostic(Diagnostic.Create(RouteNotComponent, invalid.Location, invalid.TypeName));
        }

        var distinct = new List<RouteModel>();
        var seenRoutes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var route in routes)
        {
            if (!route.DerivesFromComponent)
            {
                continue;
            }

            if (!seenRoutes.Add(route.RouteName))
            {
                context.ReportDiagnostic(Diagnostic.Create(DuplicateRoute, route.Location, route.RouteName, route.TypeName));
                continue;
            }

            distinct.Add(route);
        }

        if (distinct.Count == 0)
        {
            return;
        }

        var constants = new List<(RouteModel Model, string Constant)>();
        var usedNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var route in distinct)
        {
            var unique = route.ConstantName;
            var suffix = 2;
            while (!usedNames.Add(unique))
            {
                unique = route.ConstantName + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
                suffix++;
            }

            constants.Add((route, unique));
        }

        var source = new CodeWriter();
        source.Header();
        source.OpenNamespace(NavigationNamespaceFor(rootNamespace, assemblyName));

        source.Line("/// <summary>Generated route names and typed navigation helpers. Do not edit.</summary>");
        source.Line("public static class Routes");
        source.OpenBlock();
        foreach (var (model, constant) in constants)
        {
            source.Line($"public const string {constant}Name = {Literals.String(model.RouteName)};");

            if (model.ParameterTypeName is null)
            {
                source.Line($"public static readonly global::Killua.DevKit.Navigation.Route {constant} = new({Literals.String(model.RouteName)});");
            }
            else
            {
                source.Line($"public static global::Killua.DevKit.Navigation.Route {constant}({model.ParameterTypeName} argument) => new({Literals.String(model.RouteName)}, argument);");
            }
        }

        source.CloseBlock();

        source.Line("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
        source.Line("public static class RouteCatalog");
        source.OpenBlock();
        source.Line("public static void Register(");
        source.Indent();
        source.Line("global::Killua.DevKit.Navigation.RouteTable table,");
        source.Line("global::Killua.DevKit.Reactor.Navigation.RouteFactory factory)");
        source.Unindent();
        source.OpenBlock();

        foreach (var (model, _) in constants)
        {
            var navItem = model.NavItem is null
                ? "null"
                : "new global::Killua.DevKit.Navigation.NavItemDescriptor(" +
                  $"{Literals.String(model.RouteName)}, {Literals.String(model.NavItem.Label)}, " +
                  $"{Literals.NullableString(model.NavItem.Icon)}, {model.NavItem.Order}, " +
                  $"{Literals.NullableString(model.NavItem.Group)}, {(model.NavItem.Footer ? "true" : "false")})";

            source.Line($"table.Add(new global::Killua.DevKit.Navigation.RouteDescriptor(");
            source.Indent();
            source.Line($"{Literals.String(model.RouteName)},");
            source.Line($"typeof({model.TypeName}),");
            source.Line($"{navItem},");
            source.Line($"Cache: {(model.Cache ? "true" : "false")},");
            source.Line($"IsStart: {(model.Start ? "true" : "false")}));");
            source.Unindent();
        }

        source.Line();
        source.Line("factory.Add(static route => route.Name switch");
        source.OpenBlock();
        foreach (var (model, _) in constants)
        {
            source.Line($"{Literals.String(model.RouteName)} => global::Microsoft.UI.Reactor.Factories.Component<{model.TypeName}>(),");
        }

        source.Line("_ => null");
        source.CloseBlock();
        source.Line(");");

        source.CloseBlock();
        source.CloseBlock();

        EmitNavigationExtensions(source, constants);
        source.CloseNamespace();

        context.AddSource($"RouteCatalog.{Names.Sanitize(assemblyName)}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static void EmitNavigationExtensions(CodeWriter source, List<(RouteModel Model, string Constant)> routes)
    {
        source.Line("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
        source.Line("public static class NavigationExtensions");
        source.OpenBlock();
        foreach (var (model, constant) in routes)
        {
            var parameters = "this global::Killua.DevKit.Reactor.Navigation.INavigationService navigation";
            var route = $"Routes.{constant}";

            if (model.ParameterTypeName is not null)
            {
                parameters += ", " + model.ParameterTypeName + " argument";
                route += "(argument)";
            }

            source.Line($"public static bool GoTo{constant}({parameters})");
            source.Indent();
            source.Line($"=> navigation.Navigate({route});");
            source.Unindent();
        }

        source.CloseBlock();
    }

    private static void EmitSettings(
        SourceProductionContext context,
        string assemblyName,
        string rootNamespace,
        ImmutableArray<SettingModel> settings)
    {
        if (settings.IsDefaultOrEmpty)
        {
            return;
        }

        foreach (var group in settings.GroupBy(static setting => setting.OwnerTypeName, StringComparer.Ordinal))
        {
            var owner = group.First();
            if (!owner.OwnerIsValid)
            {
                context.ReportDiagnostic(Diagnostic.Create(SettingOwner, owner.Location, owner.OwnerTypeName));
                continue;
            }

            var source = new CodeWriter();
            source.Header();
            source.OpenNamespace(owner.OwnerNamespace);

            source.Line($"partial class {owner.OwnerName}");
            source.OpenBlock();

            var definitions = new List<(SettingModel Model, string Field)>();
            foreach (var setting in group)
            {
                if (!setting.IsValid)
                {
                    context.ReportDiagnostic(Diagnostic.Create(SettingShape, setting.Location, setting.PropertyName));
                    continue;
                }

                var field = setting.PropertyName + "Setting";
                definitions.Add((setting, field));

                if (setting.DefaultUnsupported)
                {
                    context.ReportDiagnostic(Diagnostic.Create(UnsupportedSettingType, setting.Location, setting.PropertyName, setting.ValueTypeName));
                }

                source.Line(
                    $"public static readonly global::Killua.DevKit.Settings.SettingDefinition<{setting.ValueTypeName}> {field} = " +
                    $"new({Literals.String(setting.Key)}, {setting.DefaultLiteral});");

                source.Line($"public partial {setting.ValueTypeName} {setting.PropertyName}");
                source.OpenBlock();
                source.Line($"get => Store.Get({field});");
                source.Line($"set => Store.Set({field}, value);");
                source.CloseBlock();
            }

            source.Line("protected override void OnSettingChanged(string key)");
            source.OpenBlock();
            source.Line("switch (key)");
            source.OpenBlock();
            foreach (var (model, _) in definitions)
            {
                source.Line($"case {Literals.String(model.Key)}:");
                source.Indent();
                source.Line($"OnPropertyChanged(nameof({model.PropertyName}));");
                source.Line("break;");
                source.Unindent();
            }

            source.CloseBlock();
            source.CloseBlock();

            source.CloseBlock();
            source.CloseNamespace();

            var hint = $"{Names.Sanitize(owner.OwnerTypeName)}.Settings.{group.Count()}.g.cs";
            context.AddSource(hint, SourceText.From(source.ToString(), Encoding.UTF8));
        }

        EmitSettingsCatalog(context, assemblyName, rootNamespace, settings);
    }

    private static void EmitSettingsCatalog(
        SourceProductionContext context,
        string assemblyName,
        string rootNamespace,
        ImmutableArray<SettingModel> settings)
    {
        var valid = settings.Where(static setting => setting.IsValid && setting.OwnerIsValid).ToImmutableArray();
        if (valid.IsEmpty)
        {
            return;
        }

        var source = new CodeWriter();
        source.Header();
        source.Line("using Microsoft.Extensions.DependencyInjection;");
        source.OpenNamespace(SettingsNamespaceFor(rootNamespace, assemblyName));

        source.Line("/// <summary>Generated metadata for every [Setting] in this assembly. Do not edit.</summary>");
        source.Line("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
        source.Line("public static class SettingsCatalog");
        source.OpenBlock();
        source.Line("public static global::System.Collections.Generic.IReadOnlyList<global::Killua.DevKit.Settings.SettingDescriptor> All { get; } =");
        source.Line("[");
        foreach (var setting in valid)
        {
            source.Indent();
            source.Line("new global::Killua.DevKit.Settings.SettingDescriptor(");
            source.Indent();
            source.Line($"{Literals.String(setting.Key)},");
            source.Line($"{Literals.String(setting.PropertyName)},");
            source.Line($"typeof({setting.OwnerTypeName}),");
            source.Line($"typeof({setting.ValueTypeName}),");
            source.Line($"global::Killua.DevKit.Settings.SettingValueKind.{setting.Kind},");
            source.Line($"{setting.DefaultLiteral},");
            source.Line($"{Literals.Double(setting.Min)},");
            source.Line($"{Literals.Double(setting.Max)},");
            source.Line($"{Literals.NullableString(setting.Group)},");
            source.Line($"{Literals.NullableString(setting.Label)},");
            source.Line($"{Literals.NullableString(setting.Description)},");
            source.Line($"{setting.Order}),");
            source.Unindent();
            source.Unindent();
        }

        source.Line("];");
        source.CloseBlock();

        source.Line("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
        source.Line("public static class SettingsRegistration");
        source.OpenBlock();
        source.Line("public static void Register(global::Microsoft.Extensions.DependencyInjection.IServiceCollection services)");
        source.OpenBlock();
        foreach (var owner in valid.Select(static setting => setting.OwnerTypeName).Distinct(StringComparer.Ordinal))
        {
            source.Line($"services.AddSingleton<{owner}>();");
        }

        source.CloseBlock();
        source.CloseBlock();

        source.CloseNamespace();
        context.AddSource($"SettingsCatalog.{Names.Sanitize(assemblyName)}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static void EmitModuleInitializer(
        SourceProductionContext context,
        string assemblyName,
        string rootNamespace,
        int moduleCount,
        int routeCount,
        int settingCount,
        ReferencedCatalogs references)
    {
        var current = RootNamespaceFor(rootNamespace, assemblyName);
        var moduleCatalogs = new List<string>();
        var routeCatalogs = new List<string>();
        var settingCatalogs = new List<string>();

        if (moduleCount > 0)
        {
            moduleCatalogs.Add($"global::{current}.Modules.ModuleCatalog");
        }

        if (routeCount > 0)
        {
            routeCatalogs.Add($"global::{current}.Navigation.RouteCatalog");
        }

        if (settingCount > 0)
        {
            settingCatalogs.Add($"global::{current}.Settings.SettingsRegistration");
        }

        moduleCatalogs.AddRange(references.ModuleCatalogs);
        routeCatalogs.AddRange(references.RouteCatalogs);
        settingCatalogs.AddRange(references.SettingCatalogs);

        if (moduleCatalogs.Count == 0 && routeCatalogs.Count == 0 && settingCatalogs.Count == 0)
        {
            return;
        }

        var source = new CodeWriter();
        source.Header();
        source.OpenNamespace(current);

        source.Line("/// <summary>Generated bootstrap. Runs before the entry point. Do not edit.</summary>");
        source.Line("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
        source.Line("internal static class DevKitAutoRegistration");
        source.OpenBlock();
        source.Line("[global::System.Runtime.CompilerServices.ModuleInitializer]");
        source.Line("internal static void Initialize() => global::Killua.DevKit.Reactor.Hosting.DevKitComposition.Register(Configure);");
        source.Line();
        source.Line("private static void Configure(global::Killua.DevKit.Reactor.Hosting.DevKitBuilder builder)");
        source.OpenBlock();

        foreach (var catalog in moduleCatalogs)
        {
            source.Line($"builder.AddModuleCatalog({catalog}.Register);");
        }

        foreach (var catalog in routeCatalogs)
        {
            source.Line($"builder.AddRouteCatalog({catalog}.Register);");
        }

        foreach (var catalog in settingCatalogs)
        {
            source.Line($"builder.AddSettingsCatalog({catalog}.Register);");
        }

        source.CloseBlock();
        source.CloseBlock();
        source.CloseNamespace();
        context.AddSource($"ModuleInitializer.{Names.Sanitize(assemblyName)}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static string RootNamespaceFor(string rootNamespace, string assemblyName) =>
        string.IsNullOrWhiteSpace(rootNamespace)
            ? "Killua.DevKit.Generated." + Names.Sanitize(assemblyName)
            : rootNamespace + ".DevKit";

    private static string ModulesNamespaceFor(string rootNamespace, string assemblyName) =>
        RootNamespaceFor(rootNamespace, assemblyName) + ".Modules";

    private static string NavigationNamespaceFor(string rootNamespace, string assemblyName) =>
        RootNamespaceFor(rootNamespace, assemblyName) + ".Navigation";

    private static string SettingsNamespaceFor(string rootNamespace, string assemblyName) =>
        RootNamespaceFor(rootNamespace, assemblyName) + ".Settings";
}


