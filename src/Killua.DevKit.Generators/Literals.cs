using System;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Killua.DevKit.Generators;

internal static class Literals
{
    public static string String(string value) => SymbolDisplay.FormatLiteral(value, quote: true);

    public static string NullableString(string? value) => value is null ? "null" : String(value);

    public static string Double(double value) =>
        double.IsNaN(value)
            ? "double.NaN"
            : value.ToString("R", CultureInfo.InvariantCulture) + "d";

    public static (string Literal, bool Unsupported) DefaultFor(AttributeData attribute, ITypeSymbol type)
    {
        var found = false;
        TypedConstant constant = default;

        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == "Default")
            {
                found = true;
                constant = argument.Value;
                break;
            }
        }

        if (!found || constant.IsNull)
        {
            return ("default", false);
        }

        return FromConstant(constant.Value, type);
    }

    private static (string Literal, bool Unsupported) FromConstant(object? value, ITypeSymbol type)
    {
        if (value is null)
        {
            return ("default", false);
        }

        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            return FromConstant(value, nullable.TypeArguments[0]);
        }

        if (type.TypeKind == TypeKind.Enum)
        {
            return value is IConvertible convertible
                ? ("(" + type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ")" +
                   convertible.ToInt64(CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture), false)
                : ("default", true);
        }

        return type.SpecialType switch
        {
            SpecialType.System_Boolean when value is bool boolean => (boolean ? "true" : "false", false),
            SpecialType.System_String when value is string text => (String(text), false),
            SpecialType.System_Char when value is char character => (SymbolDisplay.FormatLiteral(character, quote: true), false),
            SpecialType.System_Int32 when value is IConvertible number => (number.ToInt32(CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture), false),
            SpecialType.System_Int64 when value is IConvertible number => (number.ToInt64(CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) + "L", false),
            SpecialType.System_UInt64 when value is IConvertible number => (number.ToUInt64(CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) + "UL", false),
            SpecialType.System_UInt32 when value is IConvertible number => (number.ToUInt32(CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) + "U", false),
            SpecialType.System_Int16 when value is IConvertible number => ("(short)" + number.ToInt16(CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture), false),
            SpecialType.System_Byte when value is IConvertible number => ("(byte)" + number.ToByte(CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture), false),
            SpecialType.System_SByte when value is IConvertible number => ("(sbyte)" + number.ToSByte(CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture), false),
            SpecialType.System_UInt16 when value is IConvertible number => ("(ushort)" + number.ToUInt16(CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture), false),
            SpecialType.System_Single when value is IConvertible number => (number.ToSingle(CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture) + "F", false),
            SpecialType.System_Double when value is IConvertible number => (number.ToDouble(CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture) + "D", false),
            _ => ("default", true)
        };
    }
}
