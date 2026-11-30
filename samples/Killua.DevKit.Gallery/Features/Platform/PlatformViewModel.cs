using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Killua.DevKit.Files;
using Killua.DevKit.Gallery.DevKit.Navigation;
using Killua.DevKit.Gallery.Features.Playground;
using Killua.DevKit.Gallery.Services;
using Killua.DevKit.Lifecycle;
using Killua.DevKit.Modules;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Network;
using Killua.DevKit.Reactor.Navigation;
using Killua.DevKit.Registry;
using Killua.DevKit.Security;

namespace Killua.DevKit.Gallery.Features.Platform;

public sealed record AdapterDisplayItem(
    string Id,
    string Header,
    string Detail);

public sealed record PlatformState(
    string LifecycleSummary,
    IReadOnlyList<string> LifecycleTimeline,
    string ElevationSummary,
    string RegistryKeyPath,
    string RegistryValueName,
    string RegistryValueData,
    string RegistryFeedback,
    string ProbeTargetPath,
    string ProbeFeedback,
    string NetworkSummary,
    IReadOnlyList<AdapterDisplayItem> Adapters,
    string StatusBanner);

public sealed partial class PlatformViewModel : DevKitViewModelBase<PlatformState>
{
    private static readonly RegistryPath s_sandboxKey =
        RegistryPath.CurrentUser(@"Software\Killua.DevKit.Gallery\Sandbox");

    private readonly IAppLifecycle _lifecycle;
    private readonly WorkbenchLifecycleTracker _tracker;
    private readonly INetworkMonitor _network;
    private readonly RegistryService _registry;
    private readonly FileSystemService _files;
    private readonly IDevKitEnvironment _environment;
    private readonly INavigationService _navigation;

    public PlatformViewModel(
        IAppLifecycle lifecycle,
        WorkbenchLifecycleTracker tracker,
        INetworkMonitor network,
        RegistryService registry,
        FileSystemService files,
        IDevKitEnvironment environment,
        INavigationService navigation)
        : base(new PlatformState(
            string.Empty,
            [],
            string.Empty,
            s_sandboxKey.DisplayName,
            "SampleKey",
            $"Hello from DevKit ({DateTimeOffset.Now:HH:mm:ss})",
            "Not written yet.",
            environment.DataDirectory,
            "Click Probe Path to inspect access flags.",
            string.Empty,
            [],
            string.Empty))
    {
        _lifecycle = lifecycle;
        _tracker = tracker;
        _network = network;
        _registry = registry;
        _files = files;
        _environment = environment;
        _navigation = navigation;
    }

    public override void OnNavigatedTo(object? parameter)
    {
        RefreshAll();
        ProbeSelectedPath();
    }

    public void SetRegistryValueName(string name) =>
        UpdateState(state => state with { RegistryValueName = name });

    public void SetRegistryValueData(string data) =>
        UpdateState(state => state with { RegistryValueData = data });

    public void SetProbeTargetPath(string path) =>
        UpdateState(state => state with { ProbeTargetPath = path });

    [RelayCommand]
    private void RefreshAll()
    {
        _network.Refresh();
        var (netSummary, adapters) = BuildNetwork(_network.Current);
        var existingValues = _registry.GetValueNames(s_sandboxKey);
        var regFeedback = existingValues.Count > 0
            ? $"Existing values ({existingValues.Count}): {string.Join(", ", existingValues)}"
            : "Sandbox key currently clean.";

        UpdateState(state => state with
        {
            LifecycleSummary = DescribeLifecycle(_lifecycle),
            LifecycleTimeline = _tracker.Snapshot(),
            ElevationSummary = DescribeElevation(),
            RegistryFeedback = regFeedback,
            NetworkSummary = netSummary,
            Adapters = adapters
        });
    }

    [RelayCommand]
    private void WriteAndVerifyRegistry()
    {
        var valueName = string.IsNullOrWhiteSpace(UiState.RegistryValueName) ? "SampleKey" : UiState.RegistryValueName.Trim();
        var data = UiState.RegistryValueData;

        if (!_registry.TryWrite(s_sandboxKey, valueName, data))
        {
            UpdateState(state => state with { RegistryFeedback = "Registry write denied." });
            return;
        }

        var probeGuid = Guid.NewGuid();
        _ = _registry.TryWrite(s_sandboxKey, "LastProbeId", probeGuid);

        var readBack = _registry.TryRead<string>(s_sandboxKey, valueName, out var text) ? text : "<unreadable>";
        var readGuid = _registry.TryRead<Guid>(s_sandboxKey, "LastProbeId", out var guid) && guid == probeGuid;
        var names = _registry.GetValueNames(s_sandboxKey);

        UpdateState(state => state with
        {
            RegistryFeedback = $"Verified '{valueName}' = \"{readBack}\"  ·  GuidCheck={readGuid}  ·  Keys=[{string.Join(", ", names)}]"
        });
    }

    [RelayCommand]
    private void CleanRegistrySandbox()
    {
        var deleted = _registry.TryDeleteKey(s_sandboxKey, recursive: true);
        UpdateState(state => state with
        {
            RegistryFeedback = deleted
                ? $"Deleted {s_sandboxKey.DisplayName}."
                : "Could not delete sandbox key."
        });
    }

    [RelayCommand]
    private void SelectAppDataPreset()
    {
        _files.EnsureDirectory(_environment.DataDirectory);
        UpdateState(state => state with { ProbeTargetPath = _environment.DataDirectory });
        ProbeSelectedPath();
    }

    [RelayCommand]
    private void SelectProgramFilesPreset()
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "KilluaDevKitProbe",
            "probe.txt");
        UpdateState(state => state with { ProbeTargetPath = path });
        ProbeSelectedPath();
    }

    [RelayCommand]
    private void SelectHostsPreset()
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            @"drivers\etc\hosts");
        UpdateState(state => state with { ProbeTargetPath = path });
        ProbeSelectedPath();
    }

    [RelayCommand]
    private void ProbeSelectedPath()
    {
        if (string.IsNullOrWhiteSpace(UiState.ProbeTargetPath))
        {
            return;
        }

        try
        {
            var report = _files.Probe(UiState.ProbeTargetPath);
            UpdateState(state => state with
            {
                ProbeFeedback = $"Resource={report.Resource}  ·  Exists={report.Exists}  ·  Read={report.CanRead}  ·  Write={report.CanWrite}  ·  Delete={report.CanDelete}  ·  Failure={report.Failure}"
            });
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            UpdateState(state => state with { ProbeFeedback = $"Invalid path: {exception.Message}" });
        }
    }

    [RelayCommand]
    private async Task SimulateProtocolDeepLinkAsync()
    {
        var uri = new Uri($"devkit-gallery://playground/simulated-{DateTimeOffset.Now:HHmmss}");
        if (_lifecycle is AppLifecycleService service)
        {
            var activation = AppActivation.FromArgumentString(uri.ToString(), isRedirected: true);
            service.NotifyActivated(activation);
            await _tracker.OnActivatedAsync(activation, CancellationToken.None);
        }

        _navigation.GoToPlayground(new PlaygroundArgs(
            $"Simulated protocol deep-link: {uri}",
            "SimulatedProtocol",
            DateTimeOffset.Now,
            1));
    }

    [RelayCommand]
    private void RestartElevated()
    {
        var result = Elevation.TryRestartElevated();
        UpdateState(state => state with
        {
            StatusBanner = result.Started
                ? "Elevated process started via UAC runas."
                : result.Error ?? "Elevation did not start."
        });
    }

    private static string DescribeLifecycle(IAppLifecycle lifecycle)
    {
        var latest = lifecycle.LatestActivation;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Initial={lifecycle.InitialActivation.Kind}  ·  Latest={latest.Kind} (redirected={latest.IsRedirected})  ·  SingleInstance={lifecycle.IsSingleInstance}  ·  WindowActive={lifecycle.IsWindowActive}");
    }

    private static string DescribeElevation()
    {
        var info = Elevation.Current;
        return $"Kind={info.Kind}  ·  IsAdministrator={info.IsAdministrator}  ·  IsElevated={info.IsElevated}  ·  IsUacEnabled={info.IsUacEnabled}  ·  RequiresElevation={Elevation.RequiresElevation}";
    }

    private static (string Summary, IReadOnlyList<AdapterDisplayItem> Adapters) BuildNetwork(NetworkStatus status)
    {
        var summary = string.Create(
            CultureInfo.InvariantCulture,
            $"Online={status.IsOnline}  ·  Connected={status.IsConnected}  ·  Internet={status.HasInternet?.ToString() ?? "unknown"}  ·  Metered={status.IsMetered?.ToString() ?? "unknown"}  ·  Profile={status.ConnectionProfileName ?? "-"}");

        var adapters = status.Interfaces
            .Take(6)
            .Select(static item => new AdapterDisplayItem(
                item.Id,
                string.Create(CultureInfo.InvariantCulture, $"{item.Name} ({item.Status} · {item.Speed / 1_000_000} Mbps)"),
                $"{item.Description}  ·  MAC={item.MacAddress ?? "-"}  ·  IPs=[{string.Join(", ", item.Addresses)}]"))
            .ToArray();

        return (summary, adapters);
    }
}
