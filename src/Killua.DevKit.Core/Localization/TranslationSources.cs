using System.Text.Json;
using System.Xml.Linq;

namespace Killua.DevKit.Localization;

public sealed class DictionaryTranslationSource : ITranslationSource
{
    private readonly Dictionary<string, Dictionary<string, string>> _tables = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _gate = new();

    public DictionaryTranslationSource()
    {
    }

    public DictionaryTranslationSource(string locale, IReadOnlyDictionary<string, string> entries, string? scope = null) =>
        AddRange(locale, entries, scope);

    public void AddRange(string locale, IReadOnlyDictionary<string, string> entries, string? scope = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(locale);
        ArgumentNullException.ThrowIfNull(entries);

        lock (_gate)
        {
            if (!_tables.TryGetValue(locale, out var table))
            {
                table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _tables[locale] = table;
            }

            foreach (var (key, value) in entries)
            {
                var composite = string.IsNullOrWhiteSpace(scope) ? key : $"{scope}:{key}";
                table[composite] = value;
                if (string.Equals(scope, "Resources", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(scope, "Common", StringComparison.OrdinalIgnoreCase))
                {
                    table.TryAdd(key, value);
                }
            }
        }
    }

    public IReadOnlyCollection<string> GetLocales()
    {
        lock (_gate)
        {
            return [.. _tables.Keys];
        }
    }

    public string? GetString(string locale, string? scope, string key)
    {
        lock (_gate)
        {
            if (!_tables.TryGetValue(locale, out var table))
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(scope) &&
                table.TryGetValue($"{scope}:{key}", out var scoped))
            {
                return scoped;
            }

            return table.GetValueOrDefault(key);
        }
    }
}

public sealed class ReswTranslationSource : ITranslationSource
{
    private readonly DictionaryTranslationSource _inner = new();

    public ReswTranslationSource(string? directory = null)
    {
        var root = directory ?? Path.Combine(AppContext.BaseDirectory, "Strings");
        if (!Directory.Exists(root))
        {
            return;
        }

        foreach (var localeDirectory in Directory.EnumerateDirectories(root))
        {
            var locale = Path.GetFileName(localeDirectory);
            if (string.IsNullOrWhiteSpace(locale))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(localeDirectory, "*.resw"))
            {
                var scope = Path.GetFileNameWithoutExtension(file);
                var entries = ParseResw(file);
                if (entries.Count > 0)
                {
                    _inner.AddRange(locale, entries, scope);
                }
            }
        }
    }

    public IReadOnlyCollection<string> GetLocales() => _inner.GetLocales();

    public string? GetString(string locale, string? scope, string key) =>
        _inner.GetString(locale, scope, key);

    private static Dictionary<string, string> ParseResw(string path)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var document = XDocument.Load(path);
            foreach (var data in document.Root?.Elements("data") ?? [])
            {
                var name = data.Attribute("name")?.Value;
                var value = data.Element("value")?.Value;
                if (!string.IsNullOrWhiteSpace(name) && value is not null)
                {
                    result[name.Replace('/', '.')] = value;
                    result[name] = value;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Xml.XmlException)
        {
        }

        return result;
    }
}

public sealed class JsonTranslationSource : ITranslationSource
{
    private readonly DictionaryTranslationSource _inner = new();

    public JsonTranslationSource(string? directory = null)
    {
        var root = directory ?? Path.Combine(AppContext.BaseDirectory, "Strings");
        if (!Directory.Exists(root))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(root, "*.json"))
        {
            var locale = Path.GetFileNameWithoutExtension(file);
            var entries = ParseJson(file);
            if (entries.Count > 0)
            {
                _inner.AddRange(locale, entries);
            }
        }

        foreach (var localeDirectory in Directory.EnumerateDirectories(root))
        {
            var locale = Path.GetFileName(localeDirectory);
            foreach (var file in Directory.EnumerateFiles(localeDirectory, "*.json"))
            {
                var scope = Path.GetFileNameWithoutExtension(file);
                var entries = ParseJson(file);
                if (entries.Count > 0)
                {
                    _inner.AddRange(locale, entries, scope);
                }
            }
        }
    }

    public IReadOnlyCollection<string> GetLocales() => _inner.GetLocales();

    public string? GetString(string locale, string? scope, string key) =>
        _inner.GetString(locale, scope, key);

    private static Dictionary<string, string> ParseJson(string path)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(path));
            Flatten(document.RootElement, prefix: null, result);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
        }

        return result;
    }

    private static void Flatten(JsonElement element, string? prefix, Dictionary<string, string> output)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    var next = string.IsNullOrEmpty(prefix) ? property.Name : $"{prefix}.{property.Name}";
                    Flatten(property.Value, next, output);
                }

                break;

            case JsonValueKind.String when !string.IsNullOrEmpty(prefix):
                output[prefix] = element.GetString() ?? string.Empty;
                break;
        }
    }
}
