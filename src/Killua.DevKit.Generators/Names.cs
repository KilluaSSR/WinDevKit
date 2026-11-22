using System.Text;

namespace Killua.DevKit.Generators;

internal static class Names
{
    public static string Sanitize(string value)
    {
        var builder = new StringBuilder(value.Length + 1);
        foreach (var character in value)
        {
            builder.Append(char.IsLetterOrDigit(character) ? character : '_');
        }

        if (builder.Length == 0)
        {
            return "_";
        }

        if (char.IsDigit(builder[0]))
        {
            builder.Insert(0, '_');
        }

        return builder.ToString();
    }

    public static string Identifier(string value, string fallback = "Value")
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            builder.Append(char.IsLetterOrDigit(character) || character == '_' ? character : '_');
        }

        var result = builder.ToString();
        if (string.IsNullOrEmpty(result))
        {
            return fallback;
        }

        return char.IsDigit(result[0]) ? "_" + result : result;
    }
}
