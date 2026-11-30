using System;
using System.Globalization;
using Microsoft.CodeAnalysis;

namespace Killua.DevKit.Generators;

internal static class Models
{
    public static bool DerivesFrom(INamedTypeSymbol symbol, string baseTypeName)
    {
        for (var type = symbol.BaseType; type is not null; type = type.BaseType)
        {
            if (type.ToDisplayString() == baseTypeName)
            {
                return true;
            }
        }

        return false;
    }

    public static bool DerivesFromNamed(INamedTypeSymbol symbol, string @namespace, string name)
    {
        for (var type = symbol.BaseType; type is not null; type = type.BaseType)
        {
            if (type.Name == name && type.ContainingNamespace.ToDisplayString() == @namespace)
            {
                return true;
            }
        }

        return false;
    }

    public static bool ImplementsInterface(INamedTypeSymbol symbol, string interfaceName)
    {
        foreach (var @interface in symbol.AllInterfaces)
        {
            if (@interface.ToDisplayString() == interfaceName)
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsAssignableTo(INamedTypeSymbol symbol, ITypeSymbol serviceType)
    {
        if (SymbolEqualityComparer.Default.Equals(symbol, serviceType))
        {
            return true;
        }

        for (var type = symbol.BaseType; type is not null; type = type.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(type, serviceType))
            {
                return true;
            }
        }

        foreach (var @interface in symbol.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(@interface, serviceType))
            {
                return true;
            }
        }

        return false;
    }

    public static string? NamedString(AttributeData attribute, string name)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name && !argument.Value.IsNull)
            {
                return argument.Value.Value as string;
            }
        }

        return null;
    }

    public static bool NamedBoolean(AttributeData attribute, string name)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name && argument.Value.Value is bool value)
            {
                return value;
            }
        }

        return false;
    }

    public static int NamedInt32(AttributeData attribute, string name)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name && argument.Value.Value is int value)
            {
                return value;
            }
        }

        return 0;
    }

    public static double NamedDouble(AttributeData attribute, string name)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name && argument.Value.Value is IConvertible convertible)
            {
                return convertible.ToDouble(CultureInfo.InvariantCulture);
            }
        }

        return double.NaN;
    }

    public static AttributeData? Find(INamedTypeSymbol symbol, string attributeName)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == attributeName)
            {
                return attribute;
            }
        }

        return null;
    }

    public static ITypeSymbol? NamedType(AttributeData attribute, string name)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name)
            {
                return argument.Value.Value as ITypeSymbol;
            }
        }

        return null;
    }

    public static string FullyQualified(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    public static bool IsAccessibleFromGeneratedCode(INamedTypeSymbol symbol)
    {
        for (var current = symbol; current is not null; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal))
            {
                return false;
            }
        }

        return true;
    }
}
