using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Killua.DevKit.Localization;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Reactor.Theming;
using Killua.DevKit.Settings;
using Microsoft.UI.Reactor.Core;

namespace Killua.DevKit.Gallery.Features.Preferences;

public sealed record SettingMetadataRow(
    string Key,
    string Summary,
    string Detail);

public sealed record PreferencesState(
    int ThemeIndex,
    int BackdropIndex,
    int LanguageIndex,
    bool UseSystemAccent,
    double PageSize,
    bool TelemetryGateEnabled,
    string StoragePath,
    IReadOnlyList<SettingMetadataRow> Descriptors);

public sealed partial class PreferencesViewModel : DevKitViewModelBase<PreferencesState>
{
    public static readonly string[] ThemeOptions = ["System", "Light", "Dark"];

    public static readonly string[] BackdropOptions = ["Mica", "MicaAlt", "DesktopAcrylic", "None"];

    public static readonly string[] LanguageOptions = ["System Default", "简体中文 (zh-CN)", "English (en-US)"];

    private static readonly ThemeMode[] s_themes = [ThemeMode.System, ThemeMode.Light, ThemeMode.Dark];

    private static readonly BackdropKind[] s_backdrops =
    [
        BackdropKind.Mica,
        BackdropKind.MicaAlt,
        BackdropKind.DesktopAcrylic,
        BackdropKind.None
    ];

    private static readonly string[] s_languages = [string.Empty, "zh-CN", "en-US"];

    private readonly AppSettings _settings;
    private readonly ILocalizationService _localization;
    private readonly string _storagePath;
    private readonly IReadOnlyList<SettingMetadataRow> _descriptors;
    private bool _subscribed;

    public PreferencesViewModel(AppSettings settings, ILocalizationService localization, ISettingsBackend backend)
        : base(CreateState(
            settings,
            backend is JsonFileSettingsBackend json ? json.Path : "MSIX ApplicationData.LocalSettings",
            BuildDescriptorRows()))
    {
        _settings = settings;
        _localization = localization;
        _storagePath = UiState.StoragePath;
        _descriptors = UiState.Descriptors;
    }

    public override void OnNavigatedTo(object? parameter)
    {
        if (!_subscribed)
        {
            _settings.PropertyChanged += OnSettingsChanged;
            _localization.PropertyChanged += OnLocalizationChanged;
            _subscribed = true;
        }

        SetState(CreateState(_settings, _storagePath, _descriptors));
    }

    public override void OnNavigatedFrom()
    {
        if (_subscribed)
        {
            _settings.PropertyChanged -= OnSettingsChanged;
            _localization.PropertyChanged -= OnLocalizationChanged;
            _subscribed = false;
        }

        base.OnNavigatedFrom();
    }

    public void SetThemeIndex(int index)
    {
        var clamped = Math.Clamp(index, 0, s_themes.Length - 1);
        _settings.Theme = s_themes[clamped];
        UpdateState(state => state with { ThemeIndex = clamped });
    }

    public void SetBackdropIndex(int index)
    {
        var clamped = Math.Clamp(index, 0, s_backdrops.Length - 1);
        _settings.Backdrop = s_backdrops[clamped];
        UpdateState(state => state with { BackdropIndex = clamped });
    }

    public void SetLanguageIndex(int index)
    {
        var clamped = Math.Clamp(index, 0, s_languages.Length - 1);
        _settings.Language = s_languages[clamped];
        UpdateState(state => state with { LanguageIndex = clamped });
    }

    public void SetUseSystemAccent(bool value)
    {
        _settings.UseSystemAccent = value;
        UpdateState(state => state with { UseSystemAccent = value });
    }

    public void SetPageSize(double value)
    {
        _settings.PageSize = (int)value;
        UpdateState(state => state with { PageSize = (int)value });
    }

    public void SetTelemetryGate(bool value)
    {
        _settings.TelemetryGateEnabled = value;
        UpdateState(state => state with { TelemetryGateEnabled = value });
    }

    [RelayCommand]
    private void RestoreDefaults()
    {
        _settings.Theme = ThemeMode.System;
        _settings.Backdrop = BackdropKind.Mica;
        _settings.Language = string.Empty;
        _settings.UseSystemAccent = true;
        _settings.PageSize = 50;
        _settings.TelemetryGateEnabled = true;
        SetState(CreateState(_settings, _storagePath, _descriptors));
    }

    private static PreferencesState CreateState(
        AppSettings settings,
        string storagePath,
        IReadOnlyList<SettingMetadataRow> descriptors)
    {
        var themeIndex = Math.Max(0, Array.IndexOf(s_themes, settings.Theme));
        var backdropIndex = Math.Max(0, Array.IndexOf(s_backdrops, settings.Backdrop));
        var languageIndex = settings.Language switch
        {
            var lang when lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase) => 1,
            var lang when lang.StartsWith("en", StringComparison.OrdinalIgnoreCase) => 2,
            _ => 0
        };

        return new PreferencesState(
            themeIndex,
            backdropIndex,
            languageIndex,
            settings.UseSystemAccent,
            settings.PageSize,
            settings.TelemetryGateEnabled,
            storagePath,
            descriptors);
    }

    private static SettingMetadataRow[] BuildDescriptorRows() =>
        Killua.DevKit.Gallery.DevKit.Settings.SettingsCatalog.All
            .Concat(Killua.DevKit.SampleModule.DevKit.Settings.SettingsCatalog.All)
            .Select(static d => new SettingMetadataRow(
                d.Key,
                $"{d.Key} ({d.Kind})",
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Owner={d.OwnerType.Name}.{d.PropertyName}  ·  Group={d.Group ?? "-"}  ·  Default={d.DefaultValue ?? "null"}")))
            .ToArray();

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs args) =>
        SetState(CreateState(_settings, _storagePath, _descriptors));

    private void OnLocalizationChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (string.Equals(args.PropertyName, nameof(ILocalizationService.Locale), StringComparison.Ordinal))
        {
            SetState(CreateState(_settings, _storagePath, _descriptors));
        }
    }
}
