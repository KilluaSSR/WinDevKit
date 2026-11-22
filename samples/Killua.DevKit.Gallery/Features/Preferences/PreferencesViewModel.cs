using System.ComponentModel;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Reactor.Theming;
using Killua.DevKit.Settings;

namespace Killua.DevKit.Gallery.Features.Preferences;

public sealed record PreferencesState(
    bool IsDarkTheme,
    bool UseSystemAccent,
    double PageSize,
    string StoragePath,
    string? Error);

public sealed class PreferencesViewModel : DevKitViewModelBase<PreferencesState>
{
    private readonly AppSettings _settings;

    public PreferencesViewModel(AppSettings settings, ISettingsBackend backend)
        : base(CreateState(settings, backend))
    {
        _settings = settings;
        settings.PropertyChanged += OnSettingsChanged;
    }

    public void SetDarkTheme(bool value)
    {
        _settings.Theme = value ? ThemeMode.Dark : ThemeMode.Light;
        UpdateState(state => state with { IsDarkTheme = value });
    }

    public void SetUseSystemAccent(bool value)
    {
        _settings.UseSystemAccent = value;
        UpdateState(state => state with { UseSystemAccent = value });
    }

    public void SetPageSize(double value)
    {
        _settings.PageSize = (int)value;
        UpdateState(state => state with { PageSize = value });
    }

    public override void OnNavigatedTo(object? parameter) => SetState(CreateState(_settings, null, UiState.StoragePath));

    public override void OnNavigatedFrom()
    {
        _settings.PropertyChanged -= OnSettingsChanged;
        base.OnNavigatedFrom();
    }

    private static PreferencesState CreateState(AppSettings settings, ISettingsBackend? backend, string? storagePath = null) =>
        new(
            settings.Theme == ThemeMode.Dark,
            settings.UseSystemAccent,
            settings.PageSize,
            storagePath ?? (backend is JsonFileSettingsBackend json ? json.Path : "MSIX ApplicationData.LocalSettings"),
            null);

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs args)
    {
        UpdateState(state => args.PropertyName switch
        {
            nameof(AppSettings.Theme) => state with { IsDarkTheme = _settings.Theme == ThemeMode.Dark },
            nameof(AppSettings.UseSystemAccent) => state with { UseSystemAccent = _settings.UseSystemAccent },
            nameof(AppSettings.PageSize) => state with { PageSize = _settings.PageSize },
            _ => state
        });
    }
}
