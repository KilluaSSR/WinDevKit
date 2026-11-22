using System;
using System.Collections.Generic;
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

    /// <summary>Matches constructed generic bases such as <c>DevKitViewModelBase&lt;TState&gt;</c>.</summary>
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
                return convertible.ToDouble(System.Globalization.CultureInfo.InvariantCulture);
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
}
