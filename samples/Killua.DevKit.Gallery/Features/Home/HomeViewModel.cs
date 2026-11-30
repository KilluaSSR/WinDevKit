using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Killua.DevKit.Gallery.DevKit.Navigation;
using Killua.DevKit.Gallery.DevKit.Settings;
using Killua.DevKit.Gallery.Features.Playground;
using Killua.DevKit.Localization;
using Killua.DevKit.Logging;
using Killua.DevKit.Modules;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Navigation;
using Killua.DevKit.Network;
using Killua.DevKit.Reactor.Navigation;
using Killua.DevKit.Reactor.Theming;
using Killua.DevKit.SampleModule.DevKit.Settings;
using Killua.DevKit.Security;
using Microsoft.UI.Reactor.Core;

namespace Killua.DevKit.Gallery.Features.Home;

public sealed record HomeState(
    string AppHeader,
    string EnvironmentBadge,
    string NetworkHeadline,
    string NetworkDetail,
    string SecurityHeadline,
    string SecurityDetail,
    string CatalogHeadline,
    string CatalogDetail,
    string LogHeadline,
    string LogDetail,
    string CustomPayload,
    int ScenarioIndex,
    int LaunchCount);

public sealed partial class HomeViewModel : DevKitViewModelBase<HomeState>
{
    public static readonly string[] Scenarios =
    [
        "Order Inspection (#2048)",
        "Audit Snapshot",
        "Plugin Sandbox"
    ];

    private readonly INavigationService _navigation;
    private readonly INetworkMonitor _network;
    private readonly IDevKitEnvironment _environment;
    private readonly RouteTable _routes;
    private readonly ILogStore _logStore;
    private readonly AppSettings _settings;
    private readonly ILocalizationService _localization;
    private readonly IThemeService _theme;
    private IDisposable? _networkSubscription;

    public HomeViewModel(
        INavigationService navigation,
        INetworkMonitor network,
        IDevKitEnvironment environment,
        RouteTable routes,
        ILogStore logStore,
        AppSettings settings,
        ILocalizationService localization,
        IThemeService theme)
        : base(BuildInitialState(environment, network.Current, routes, logStore))
    {
        _navigation = navigation;
        _network = network;
        _environment = environment;
        _routes = routes;
        _logStore = logStore;
        _settings = settings;
        _localization = localization;
        _theme = theme;
    }

    public override void OnNavigatedTo(object? parameter)
    {
        _networkSubscription ??= _network.Subscribe(new NetworkObserver(this));
        RefreshMetrics(_network.Current);
    }

    public override void OnNavigatedFrom()
    {
        _networkSubscription?.Dispose();
        _networkSubscription = null;
        base.OnNavigatedFrom();
    }

    public void SetCustomPayload(string value) =>
        UpdateState(state => state with { CustomPayload = value });

    public void SetScenarioIndex(int index) =>
        UpdateState(state => state with { ScenarioIndex = Math.Clamp(index, 0, Scenarios.Length - 1) });

    [RelayCommand]
    private void ToggleLanguage()
    {
        var next = _localization.Locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? "en-US"
            : "zh-CN";
        _settings.Language = next;
    }

    [RelayCommand]
    private void CycleTheme()
    {
        _settings.Theme = _theme.Mode switch
        {
            ThemeMode.System => ThemeMode.Dark,
            ThemeMode.Dark => ThemeMode.Light,
            _ => ThemeMode.System
        };
    }

    [RelayCommand]
    private void CycleBackdrop()
    {
        _settings.Backdrop = _theme.Backdrop switch
        {
            BackdropKind.Mica => BackdropKind.MicaAlt,
            BackdropKind.MicaAlt => BackdropKind.DesktopAcrylic,
            _ => BackdropKind.Mica
        };
    }

    [RelayCommand]
    private void LaunchPlayground()
    {
        var count = UiState.LaunchCount + 1;
        UpdateState(state => state with { LaunchCount = count });
        var scenario = Scenarios[Math.Clamp(UiState.ScenarioIndex, 0, Scenarios.Length - 1)];
        var message = string.IsNullOrWhiteSpace(UiState.CustomPayload)
            ? $"Launched from Overview (#{count})"
            : UiState.CustomPayload;

        _navigation.GoToPlayground(new PlaygroundArgs(message, scenario, DateTimeOffset.Now, 1));
    }

    [RelayCommand]
    private void OpenStateLab() => _navigation.GoToStateLab();

    [RelayCommand]
    private void OpenPlatform() => _navigation.GoToPlatform();

    [RelayCommand]
    private void OpenDiagnostics() => _navigation.GoToDiagnostics();

    [RelayCommand]
    private void OpenPreferences() => _navigation.GoToPreferences();

    private void RefreshMetrics(NetworkStatus networkStatus)
    {
        var (netHead, netDetail) = DescribeNetwork(networkStatus);
        var (secHead, secDetail) = DescribeElevation();
        var (catHead, catDetail) = DescribeCatalogs(_routes);
        var logEntries = _logStore.Snapshot(200);

        UpdateState(state => state with
        {
            EnvironmentBadge = $"{_environment.AppId} v{_environment.Version}  ·  {(_environment.IsPackaged ? "MSIX Packaged" : "Unpackaged")}",
            NetworkHeadline = netHead,
            NetworkDetail = netDetail,
            SecurityHeadline = secHead,
            SecurityDetail = secDetail,
            CatalogHeadline = catHead,
            CatalogDetail = catDetail,
            LogHeadline = string.Create(CultureInfo.InvariantCulture, $"{logEntries.Count} entries"),
            LogDetail = logEntries.Count > 0 ? logEntries[^1].Category : "Ready"
        });
    }

    private static HomeState BuildInitialState(
        IDevKitEnvironment environment,
        NetworkStatus network,
        RouteTable routes,
        ILogStore logStore)
    {
        var (netHead, netDetail) = DescribeNetwork(network);
        var (secHead, secDetail) = DescribeElevation();
        var (catHead, catDetail) = DescribeCatalogs(routes);
        var logs = logStore.Snapshot(200);

        return new HomeState(
            environment.AppName,
            $"{environment.AppId} v{environment.Version}  ·  {(environment.IsPackaged ? "MSIX Packaged" : "Unpackaged")}",
            netHead,
            netDetail,
            secHead,
            secDetail,
            catHead,
            catDetail,
            string.Create(CultureInfo.InvariantCulture, $"{logs.Count} entries"),
            logs.Count > 0 ? logs[^1].Category : "Ready",
            "Typed record payload from Overview",
            0,
            0);
    }

    private static (string Headline, string Detail) DescribeNetwork(NetworkStatus status)
    {
        var headline = status.IsOnline
            ? "Online"
            : status.IsConnected ? "Local Only" : "Offline";
        var upCount = status.Interfaces.Count(static item => item.Status == System.Net.NetworkInformation.OperationalStatus.Up);
        var profile = status.ConnectionProfileName ?? "No profile";
        return (headline, string.Create(CultureInfo.InvariantCulture, $"{profile} · {upCount} active adapters"));
    }

    private static (string Headline, string Detail) DescribeElevation()
    {
        var info = Elevation.Current;
        var headline = info.Kind switch
        {
            ElevationKind.ElevatedAdministrator => "Elevated Admin",
            ElevationKind.AdministratorNotElevated => "Split-Token Admin",
            _ => "Standard User"
        };
        var detail = $"Admin={info.IsAdministrator}, Elevated={info.IsElevated}, UAC={info.IsUacEnabled}";
        return (headline, detail);
    }

    private static (string Headline, string Detail) DescribeCatalogs(RouteTable routes)
    {
        var settingsCount = Killua.DevKit.Gallery.DevKit.Settings.SettingsCatalog.All.Count +
                            Killua.DevKit.SampleModule.DevKit.Settings.SettingsCatalog.All.Count;
        return (
            string.Create(CultureInfo.InvariantCulture, $"{routes.Routes.Count} Routes · {settingsCount} Settings"),
            string.Create(CultureInfo.InvariantCulture, $"{routes.NavItems.Count} NavItems across 2 assemblies"));
    }

    private sealed class NetworkObserver(HomeViewModel owner) : IObserver<NetworkStatus>
    {
        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(NetworkStatus value) => owner.RefreshMetrics(value);
    }
}
