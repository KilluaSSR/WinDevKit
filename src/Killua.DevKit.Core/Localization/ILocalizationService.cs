using System.ComponentModel;
using System.Globalization;

namespace Killua.DevKit.Localization;

public interface ITranslationSource
{
    IReadOnlyCollection<string> GetLocales();

    string? GetString(string locale, string? scope, string key);
}

public interface ILocalizationService : INotifyPropertyChanged
{
    CultureInfo Culture { get; }

    string Locale { get; }

    string DefaultLocale { get; }

    IReadOnlyList<string> SupportedLocales { get; }

    string this[string key] { get; }

    event EventHandler<CultureInfo>? LocaleChanged;

    void SetLocale(string? locale);

    string GetString(string key, string? fallback = null);

    string? TryGetString(string locale, string? scope, string key);

    string Format(string key, params object?[] args);
}
