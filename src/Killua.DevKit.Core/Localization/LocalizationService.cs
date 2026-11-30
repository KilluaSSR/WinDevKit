using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Killua.DevKit.Threading;

namespace Killua.DevKit.Localization;

public sealed class LocalizationService : ObservableObject, ILocalizationService
{
    private static readonly CultureInfo s_systemUiCulture = DetectSystemUiCulture();

    private readonly List<ITranslationSource> _sources = [];
    private readonly Lock _gate = new();
    private CultureInfo _culture;
    private IUiDispatcher? _dispatcher;

    public LocalizationService(
        IEnumerable<ITranslationSource>? sources = null,
        string defaultLocale = "en-US",
        string? initialLocale = null,
        IUiDispatcher? dispatcher = null)
    {
        DefaultLocale = string.IsNullOrWhiteSpace(defaultLocale) ? "en-US" : defaultLocale;
        _dispatcher = dispatcher;

        if (sources is not null)
        {
            _sources.AddRange(sources);
        }

        _culture = ResolveCulture(initialLocale);
        ApplyThreadCulture(_culture);
    }

    public CultureInfo Culture
    {
        get
        {
            lock (_gate)
            {
                return _culture;
            }
        }
    }

    public string Locale => Culture.Name;

    public string DefaultLocale { get; }

    public IReadOnlyList<string> SupportedLocales
    {
        get
        {
            lock (_gate)
            {
                var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { DefaultLocale };
                foreach (var source in _sources)
                {
                    foreach (var locale in source.GetLocales())
                    {
                        if (!string.IsNullOrWhiteSpace(locale))
                        {
                            set.Add(locale);
                        }
                    }
                }

                return [.. set.OrderBy(static locale => locale, StringComparer.OrdinalIgnoreCase)];
            }
        }
    }

    public string this[string key] => GetString(key);

    public event EventHandler<CultureInfo>? LocaleChanged;

    public void AttachDispatcher(IUiDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        lock (_gate)
        {
            _dispatcher = dispatcher;
        }
    }

    public void AddSource(ITranslationSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        lock (_gate)
        {
            _sources.Add(source);
        }

        NotifyChanged(Culture);
    }

    public void SetLocale(string? locale)
    {
        var next = ResolveCulture(locale);
        lock (_gate)
        {
            if (string.Equals(_culture.Name, next.Name, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _culture = next;
        }

        ApplyThreadCulture(next);
        NotifyChanged(next);
    }

    public string GetString(string key, string? fallback = null)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return fallback ?? string.Empty;
        }

        var (scope, localKey) = SplitKey(key);
        var activeLocale = Locale;

        return LookupChain(activeLocale, scope, localKey)
            ?? (string.Equals(activeLocale, DefaultLocale, StringComparison.OrdinalIgnoreCase)
                ? null
                : LookupChain(DefaultLocale, scope, localKey))
            ?? fallback
            ?? key;
    }

    public string? TryGetString(string locale, string? scope, string key)
    {
        if (string.IsNullOrWhiteSpace(locale) || string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        return LookupChain(locale, scope, key);
    }

    public string Format(string key, params object?[] args)
    {
        var template = GetString(key);
        return args is null || args.Length == 0
            ? template
            : string.Format(Culture, template, args);
    }

    private string? LookupChain(string locale, string? scope, string key)
    {
        ITranslationSource[] snapshot;
        lock (_gate)
        {
            snapshot = [.. _sources];
        }

        var current = locale;
        while (!string.IsNullOrEmpty(current))
        {
            for (var index = snapshot.Length - 1; index >= 0; index--)
            {
                var value = snapshot[index].GetString(current, scope, key);
                if (value is not null)
                {
                    return value;
                }
            }

            var dash = current.LastIndexOf('-');
            current = dash > 0 ? current[..dash] : string.Empty;
        }

        return null;
    }

    private static (string? Scope, string Key) SplitKey(string key)
    {
        var colon = key.IndexOf(':', StringComparison.Ordinal);
        return colon > 0 && colon < key.Length - 1
            ? (key[..colon], key[(colon + 1)..])
            : (null, key);
    }

    private static CultureInfo DetectSystemUiCulture()
    {
        var current = CultureInfo.CurrentUICulture;
        if (!string.IsNullOrEmpty(current.Name))
        {
            return current;
        }

        var installed = CultureInfo.InstalledUICulture;
        return string.IsNullOrEmpty(installed.Name) ? CultureInfo.GetCultureInfo("en-US") : installed;
    }

    private static CultureInfo ResolveCulture(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale) ||
            string.Equals(locale, "system", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(locale, "default", StringComparison.OrdinalIgnoreCase))
        {
            return s_systemUiCulture;
        }

        try
        {
            return CultureInfo.GetCultureInfo(locale);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.GetCultureInfo("en-US");
        }
    }

    private static void ApplyThreadCulture(CultureInfo culture)
    {
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
    }

    private void NotifyChanged(CultureInfo culture)
    {
        IUiDispatcher? dispatcher;
        lock (_gate)
        {
            dispatcher = _dispatcher;
        }

        void Publish()
        {
            OnPropertyChanged(nameof(Culture));
            OnPropertyChanged(nameof(Locale));
            OnPropertyChanged(nameof(SupportedLocales));
            OnPropertyChanged("Item[]");
            LocaleChanged?.Invoke(this, culture);
        }

        if (dispatcher is { HasThreadAccess: false })
        {
            dispatcher.TryEnqueue(Publish);
            return;
        }

        Publish();
    }
}
