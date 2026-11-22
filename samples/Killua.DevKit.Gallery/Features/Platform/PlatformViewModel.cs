using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Killua.DevKit.Files;
using Killua.DevKit.Modules;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Network;
using Killua.DevKit.Registry;
using Killua.DevKit.Security;

namespace Killua.DevKit.Gallery.Features.Platform;

public sealed record PlatformState(
    string NetworkSummary,
    string NetworkInterfaces,
    string RegistrySummary,
    string FileSummary,
    string ProtectedFileSummary,
    string AdminSummary,
    string Message);

public sealed partial class PlatformViewModel : DevKitViewModelBase<PlatformState>
{
    private readonly INetworkMonitor _network;
    private readonly RegistryService _registry;
    private readonly FileSystemService _files;
    private readonly IDevKitEnvironment _environment;

    public PlatformViewModel(
        INetworkMonitor network,
        RegistryService registry,
        FileSystemService files,
        IDevKitEnvironment environment)
        : base(new PlatformState("Loading...", string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty))
    {
        _network = network;
        _registry = registry;
        _files = files;
        _environment = environment;
    }

    public override void OnNavigatedTo(object? parameter) => Refresh();

    [RelayCommand]
    private void Refresh()
    {
        var (network, interfaces) = DescribeNetwork();

        UpdateState(_ => new PlatformState(
            network,
            interfaces,
            DescribeRegistry(),
            DescribeFiles(),
            DescribeProtectedFile(),
            DescribeElevation(),
            Message: string.Empty));
    }

    [RelayCommand]
    private void RestartElevated()
    {
        var result = Elevation.TryRestartElevated();
        UpdateState(state => state with
        {
            Message = result.Started ? "UAC prompt opened in a new process." : result.Error ?? "Elevation failed."
        });
    }

    private (string Summary, string Interfaces) DescribeNetwork()
    {
        var status = _network.Current;
        var summary = string.Create(
            CultureInfo.InvariantCulture,
            $"Network: connected={status.IsConnected}, internet={status.HasInternet?.ToString() ?? "unknown"}, metered={status.IsMetered?.ToString() ?? "unknown"}, profile={status.ConnectionProfileName ?? "-"}");

        var interfaces = string.Join(
            Environment.NewLine,
            status.Interfaces.Take(4).Select(networkInterface =>
                $"{networkInterface.Name} | {networkInterface.Type} | {networkInterface.Status} | {networkInterface.Speed / 1_000_000} Mbps | {string.Join(", ", networkInterface.Addresses)}"));

        return (summary, interfaces);
    }

    private string DescribeRegistry()
    {
        var path = RegistryPath.CurrentUser(@"Software\Killua.DevKit.Gallery");
        var timestamp = DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture);

        if (!_registry.TryWrite(path, "LastProbe", timestamp))
        {
            return "Registry: HKCU write denied.";
        }

        return _registry.TryRead<string>(path, "LastProbe", out var value) && value is not null
            ? $"Registry: HKCU\\Software\\Killua.DevKit.Gallery LastProbe = {value}"
            : "Registry: value written but not readable.";
    }

    private string DescribeFiles()
    {
        try
        {
            _files.EnsureDirectory(_environment.DataDirectory);

            var probeFile = Path.Combine(_environment.DataDirectory, "probe.txt");
            File.WriteAllText(probeFile, "probe");

            var directory = _files.Probe(_environment.DataDirectory);
            var file = _files.Probe(probeFile);

            return $"Files: dir(read={directory.CanRead}, write={directory.CanWrite}); file(exists={file.Exists}, read={file.CanRead}, write={file.CanWrite}, delete={file.CanDelete})";
        }
        catch (DevKitAccessDeniedException exception)
        {
            return $"Files: denied for {exception.Path}, requiresElevation={exception.RequiresElevation}";
        }
    }

    private string DescribeProtectedFile()
    {
        try
        {
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var path = Path.Combine(programFiles, "KilluaDevKitProbe", "probe.txt");
            var report = _files.Probe(path);
            return $"Protected path: {path} exists={report.Exists}, write={report.CanWrite}, failure={report.Failure}";
        }
        catch (Exception exception) when (exception is ArgumentException or IOException)
        {
            return $"Protected path: unavailable ({exception.Message})";
        }
    }

    private static string DescribeElevation()
    {
        var info = Elevation.Current;
        return $"Admin: kind={info.Kind}, administrator={info.IsAdministrator}, elevated={info.IsElevated}, uac={info.IsUacEnabled}, requiresElevation={Elevation.RequiresElevation}";
    }
}
