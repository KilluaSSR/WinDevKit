using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Killua.DevKit.Generators;

internal sealed record ModuleModel(string TypeName, int Order, bool IsValid, Location? Location)
{
    public static ModuleModel? Create(GeneratorAttributeSyntaxContext context)
    {
        if (context.TargetSymbol is not INamedTypeSymbol symbol)
        {
            return null;
        }

        var isValid =
            symbol.TypeKind == TypeKind.Class &&
            !symbol.IsAbstract &&
            !symbol.IsStatic &&
            !symbol.IsGenericType &&
            Models.IsAccessibleFromGeneratedCode(symbol) &&
            symbol.InstanceConstructors.Any(static constructor =>
                constructor.Parameters.Length == 0 &&
                constructor.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal);

        var order = context.Attributes.Length > 0 ? Models.NamedInt32(context.Attributes[0], "Order") : 0;

        return new ModuleModel(Models.FullyQualified(symbol), order, isValid, symbol.Locations.FirstOrDefault());
    }
}

internal sealed record NavItemModel(
    string Label,
    string? Icon,
    int Order,
    string? Group,
    bool Footer,
    string? Key,
    string? LabelKey,
    string? GroupKey);

internal sealed record ServiceModel(
    string TypeName,
    string? ServiceTypeName,
    string Lifetime,
    bool IsValid,
    bool IsScoped,
    bool IsServiceTypeValid,
    bool IsLifecycleHandler,
    bool IsTranslationSource,
    Location? Location)
{
    private const string LifecycleHandlerInterface = "Killua.DevKit.Lifecycle.IAppLifecycleHandler";
    private const string TranslationSourceInterface = "Killua.DevKit.Localization.ITranslationSource";

    public static ServiceModel? Create(GeneratorSyntaxContext context)
    {
        if (context.SemanticModel.GetDeclaredSymbol(context.Node) is not INamedTypeSymbol symbol)
        {
            return null;
        }

        var attribute = Models.Find(symbol, "Killua.DevKit.Modules.DevKitServiceAttribute");
        var isViewModel = Models.DerivesFromNamed(symbol, "Killua.DevKit.Mvvm", "DevKitViewModelBase");
        var isLifecycleHandler = Models.ImplementsInterface(symbol, LifecycleHandlerInterface);

        if (attribute is null && !isViewModel && !isLifecycleHandler)
        {
            return null;
        }

        var isValid =
            symbol.TypeKind == TypeKind.Class &&
            !symbol.IsAbstract &&
            !symbol.IsStatic &&
            !symbol.IsGenericType &&
            Models.IsAccessibleFromGeneratedCode(symbol) &&
            symbol.InstanceConstructors.Any(static constructor => constructor.DeclaredAccessibility == Accessibility.Public);

        if (!isValid && attribute is null)
        {
            return null;
        }

        var isScoped = false;
        string lifetime;
        if (attribute is null)
        {
            lifetime = isLifecycleHandler ? "Singleton" : "Transient";
        }
        else if (attribute.ConstructorArguments.Length > 0 && attribute.ConstructorArguments[0].Value is int value)
        {
            switch (value)
            {
                case 0:
                    lifetime = "Singleton";
                    break;
                case 1:
                    lifetime = "Scoped";
                    isScoped = true;
                    break;
                default:
                    lifetime = "Transient";
                    break;
            }
        }
        else
        {
            lifetime = "Singleton";
        }

        var serviceType = attribute is null ? null : Models.NamedType(attribute, "ServiceType");
        var isServiceTypeValid = serviceType is null || Models.IsAssignableTo(symbol, serviceType);
        var isTranslationSource = attribute is not null && Models.ImplementsInterface(symbol, TranslationSourceInterface);

        return new ServiceModel(
            Models.FullyQualified(symbol),
            serviceType is null ? null : Models.FullyQualified(serviceType),
            lifetime,
            isValid,
            isScoped,
            isServiceTypeValid,
            isLifecycleHandler,
            isTranslationSource,
            symbol.Locations.FirstOrDefault());
    }
}

internal sealed record RouteModel(
    string TypeName,
    string RouteName,
    string ConstantName,
    bool Start,
    bool Cache,
    string? ParameterTypeName,
    NavItemModel? NavItem,
    bool DerivesFromComponent,
    Location? Location)
{
    public static RouteModel? Create(GeneratorAttributeSyntaxContext context)
    {
        if (context.TargetSymbol is not INamedTypeSymbol symbol || context.Attributes.Length == 0)
        {
            return null;
        }

        var attribute = context.Attributes[0];
        var route = attribute.ConstructorArguments.Length > 0 ? attribute.ConstructorArguments[0].Value as string : null;
        if (string.IsNullOrWhiteSpace(route))
        {
            return null;
        }

        var explicitName = Models.NamedString(attribute, "Name");
        var constant = explicitName ?? (symbol.Name.EndsWith("Component", StringComparison.Ordinal) ? symbol.Name.Substring(0, symbol.Name.Length - 9) : symbol.Name);

        var parameter = Models.Find(symbol, "Killua.DevKit.Navigation.RouteParameterAttribute");
        var parameterType = parameter?.ConstructorArguments.FirstOrDefault().Value as ITypeSymbol;

        var navigation = Models.Find(symbol, "Killua.DevKit.Navigation.NavItemAttribute");
        NavItemModel? navItem = null;
        if (navigation is not null && navigation.ConstructorArguments.Length > 0)
        {
            navItem = new NavItemModel(
                navigation.ConstructorArguments[0].Value as string ?? string.Empty,
                Models.NamedString(navigation, "Icon"),
                Models.NamedInt32(navigation, "Order"),
                Models.NamedString(navigation, "Group"),
                Models.NamedBoolean(navigation, "Footer"),
                Models.NamedString(navigation, "Key"),
                Models.NamedString(navigation, "LabelKey"),
                Models.NamedString(navigation, "GroupKey"));
        }

        var isValidComponent =
            Models.DerivesFrom(symbol, "Microsoft.UI.Reactor.Core.Component") &&
            Models.IsAccessibleFromGeneratedCode(symbol) &&
            !symbol.IsAbstract &&
            !symbol.IsGenericType;

        return new RouteModel(
            Models.FullyQualified(symbol),
            route!,
            Names.Identifier(constant, "Route"),
            Models.NamedBoolean(attribute, "Start"),
            Models.NamedBoolean(attribute, "Cache"),
            parameterType is null ? null : Models.FullyQualified(parameterType),
            navItem,
            isValidComponent,
            symbol.Locations.FirstOrDefault());
    }
}

internal sealed record SettingModel(
    string OwnerTypeName,
    string OwnerName,
    string? OwnerNamespace,
    string PropertyName,
    string Key,
    string ValueTypeName,
    string DefaultLiteral,
    bool DefaultUnsupported,
    double Min,
    double Max,
    string? Group,
    string? Label,
    string? Description,
    int Order,
    string Kind,
    bool IsValid,
    bool OwnerIsValid,
    string AssemblyName,
    Location? Location)
{
    public static SettingModel? Create(GeneratorAttributeSyntaxContext context)
    {
        if (context.TargetSymbol is not IPropertySymbol property || context.Attributes.Length == 0)
        {
            return null;
        }

        var attribute = context.Attributes[0];
        var owner = property.ContainingType;
        var (defaultLiteral, unsupported) = Literals.DefaultFor(attribute, property.Type);
        var min = Models.NamedDouble(attribute, "Min");
        var max = Models.NamedDouble(attribute, "Max");

        var isValid =
            property.IsPartialDefinition &&
            !property.IsStatic &&
            property.SetMethod is { IsInitOnly: false } &&
            property.GetMethod is not null &&
            owner.ContainingType is null &&
            !owner.IsStatic;

        var ownerIsValid =
            Models.DerivesFrom(owner, "Killua.DevKit.Settings.DevKitSettings") &&
            Models.IsAccessibleFromGeneratedCode(owner);

        var kind = property.Type.SpecialType switch
        {
            SpecialType.System_Boolean => "Toggle",
            SpecialType.System_String => "Text",
            _ when property.Type.TypeKind == TypeKind.Enum => "Choice",
            _ when IsNumeric(property.Type) => double.IsNaN(min) && double.IsNaN(max) ? "Number" : "Slider",
            _ => "Custom"
        };

        return new SettingModel(
            Models.FullyQualified(owner),
            owner.Name,
            owner.ContainingNamespace.IsGlobalNamespace ? null : owner.ContainingNamespace.ToDisplayString(),
            property.Name,
            Models.NamedString(attribute, "Key") ?? owner.Name + "." + property.Name,
            Models.FullyQualified(property.Type),
            defaultLiteral,
            unsupported,
            min,
            max,
            Models.NamedString(attribute, "Group"),
            Models.NamedString(attribute, "Label"),
            Models.NamedString(attribute, "Description"),
            Models.NamedInt32(attribute, "Order"),
            kind,
            isValid,
            ownerIsValid,
            context.SemanticModel.Compilation.AssemblyName ?? "Assembly",
            property.Locations.FirstOrDefault());
    }

    private static bool IsNumeric(ITypeSymbol type) =>
        type.SpecialType
            is SpecialType.System_Byte
            or SpecialType.System_SByte
            or SpecialType.System_Int16
            or SpecialType.System_UInt16
            or SpecialType.System_Int32
            or SpecialType.System_UInt32
            or SpecialType.System_Int64
            or SpecialType.System_UInt64
            or SpecialType.System_Single
            or SpecialType.System_Double
            or SpecialType.System_Decimal;
}

internal sealed record ReferencedCatalogs(string Modules, string Routes, string Settings)
{
    private const char Separator = '\u001f';

    public IReadOnlyList<string> ModuleCatalogs => Split(Modules);

    public IReadOnlyList<string> RouteCatalogs => Split(Routes);

    public IReadOnlyList<string> SettingCatalogs => Split(Settings);

    public static ReferencedCatalogs Discover(Compilation compilation)
    {
        var modules = new List<string>();
        var routes = new List<string>();
        var settings = new List<string>();

        foreach (var reference in compilation.References)
        {
            if (compilation.GetAssemblyOrModuleSymbol(reference) is not IAssemblySymbol assembly)
            {
                continue;
            }

            var root = GetGeneratedNamespace(assembly);
            var modulesCatalog = root + ".Modules.ModuleCatalog";
            var routesCatalog = root + ".Navigation.RouteCatalog";
            var settingsCatalog = root + ".Settings.SettingsRegistration";

            if (compilation.GetTypeByMetadataName(modulesCatalog) is not null)
            {
                modules.Add("global::" + modulesCatalog);
            }

            if (compilation.GetTypeByMetadataName(routesCatalog) is not null)
            {
                routes.Add("global::" + routesCatalog);
            }

            if (compilation.GetTypeByMetadataName(settingsCatalog) is not null)
            {
                settings.Add("global::" + settingsCatalog);
            }
        }

        return new ReferencedCatalogs(
            string.Join(Separator.ToString(), modules.OrderBy(static name => name, StringComparer.Ordinal)),
            string.Join(Separator.ToString(), routes.OrderBy(static name => name, StringComparer.Ordinal)),
            string.Join(Separator.ToString(), settings.OrderBy(static name => name, StringComparer.Ordinal)));
    }

    private static string[] Split(string value) =>
        string.IsNullOrEmpty(value) ? [] : value.Split(Separator);

    private static string GetGeneratedNamespace(IAssemblySymbol assembly)
    {
        foreach (var attribute in assembly.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == "Killua.DevKit.Modules.DevKitGeneratedNamespaceAttribute" &&
                attribute.ConstructorArguments.Length > 0 &&
                attribute.ConstructorArguments[0].Value is string @namespace)
            {
                return @namespace;
            }
        }

        return "Killua.DevKit.Generated." + Names.Sanitize(assembly.Name);
    }
}
