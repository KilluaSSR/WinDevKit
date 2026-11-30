using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using Killua.DevKit.Modules;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Threading;
using Windows.Networking.Connectivity;
using WinRTNetworkInformation = Windows.Networking.Connectivity.NetworkInformation;

namespace Killua.DevKit.Network;

[DevKitService(ServiceType = typeof(INetworkMonitor))]
public sealed class NetworkMonitor : INetworkMonitor
{
    private readonly StateObservable<NetworkStatus> _changes;
    private readonly IUiDispatcher? _dispatcher;
    private readonly Lock _gate = new();
    private NetworkStatus _current;
    private bool _disposed;

    public NetworkMonitor(IUiDispatcher? dispatcher = null)
    {
        _dispatcher = dispatcher;
        _current = Capture();
        _changes = new StateObservable<NetworkStatus>(() => Current);

        NetworkChange.NetworkAddressChanged += OnAddressChanged;
        NetworkChange.NetworkAvailabilityChanged += OnAvailabilityChanged;
    }

    public NetworkStatus Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public IDisposable Subscribe(IObserver<NetworkStatus> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        return _changes.Subscribe(observer);
    }

    public void Refresh()
    {
        var next = Capture();

        lock (_gate)
        {
            if (_disposed || HasEquivalentSnapshot(_current, next))
            {
                return;
            }

            _current = next;
        }

        if (_dispatcher is { HasThreadAccess: false })
        {
            _dispatcher.TryEnqueue(() => PublishIfCurrent(next));
            return;
        }

        _changes.Publish(next);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        NetworkChange.NetworkAddressChanged -= OnAddressChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnAvailabilityChanged;
    }

    internal static bool HasEquivalentSnapshot(NetworkStatus left, NetworkStatus right)
    {
        if (left.IsConnected != right.IsConnected ||
            left.HasInternet != right.HasInternet ||
            left.IsMetered != right.IsMetered ||
            !string.Equals(left.ConnectionProfileName, right.ConnectionProfileName, StringComparison.Ordinal) ||
            left.Interfaces.Count != right.Interfaces.Count)
        {
            return false;
        }

        for (var index = 0; index < left.Interfaces.Count; index++)
        {
            if (!HasEquivalentInterface(left.Interfaces[index], right.Interfaces[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasEquivalentInterface(NetworkInterfaceInfo left, NetworkInterfaceInfo right) =>
        string.Equals(left.Id, right.Id, StringComparison.Ordinal) &&
        string.Equals(left.Name, right.Name, StringComparison.Ordinal) &&
        string.Equals(left.Description, right.Description, StringComparison.Ordinal) &&
        left.Type == right.Type &&
        left.Status == right.Status &&
        left.Speed == right.Speed &&
        left.SupportsIPv4 == right.SupportsIPv4 &&
        left.SupportsIPv6 == right.SupportsIPv6 &&
        string.Equals(left.MacAddress, right.MacAddress, StringComparison.Ordinal) &&
        left.Addresses.SequenceEqual(right.Addresses) &&
        left.Gateways.SequenceEqual(right.Gateways) &&
        left.DnsServers.SequenceEqual(right.DnsServers);

    private void PublishIfCurrent(NetworkStatus status)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
        }

        _changes.Publish(status);
    }

    private void OnAddressChanged(object? sender, EventArgs args) => Refresh();

    private void OnAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs args) => Refresh();

    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    private static NetworkStatus Capture()
    {
        var interfaces = new List<NetworkInterfaceInfo>();

        try
        {
            foreach (var networkInterface in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                try
                {
                    var properties = networkInterface.GetIPProperties();
                    var addresses = properties.UnicastAddresses
                        .Select(static address => address.Address)
                        .Where(static address => !IPAddress.IsLoopback(address))
                        .ToArray();

                    interfaces.Add(new NetworkInterfaceInfo(
                        networkInterface.Id,
                        networkInterface.Name,
                        networkInterface.Description,
                        networkInterface.NetworkInterfaceType,
                        networkInterface.OperationalStatus,
                        ReadSpeed(networkInterface),
                        networkInterface.Supports(NetworkInterfaceComponent.IPv4),
                        networkInterface.Supports(NetworkInterfaceComponent.IPv6),
                        addresses,
                        [.. properties.GatewayAddresses.Select(static gateway => gateway.Address)],
                        [.. properties.DnsAddresses],
                        FormatMac(networkInterface.GetPhysicalAddress())));
                }
                catch (Exception exception) when (exception is NetworkInformationException or PlatformNotSupportedException)
                {
                }
            }
        }
        catch (NetworkInformationException)
        {
        }

        var isConnected = NetworkInterface.GetIsNetworkAvailable();
        bool? hasInternet = null;
        bool? isMetered = null;
        string? profileName = null;

        try
        {
            var profile = WinRTNetworkInformation.GetInternetConnectionProfile();
            if (profile is null)
            {
                hasInternet = false;
            }
            else
            {
                hasInternet = profile.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.InternetAccess;
                isMetered = profile.GetConnectionCost()?.NetworkCostType
                    is NetworkCostType.Fixed or NetworkCostType.Variable;
                profileName = profile.ProfileName;
            }
        }
        catch (Exception)
        {
        }

        return new NetworkStatus(
            isConnected,
            hasInternet,
            isMetered,
            profileName,
            interfaces,
            DateTimeOffset.Now);
    }

    private static long ReadSpeed(NetworkInterface networkInterface)
    {
        try
        {
            var speed = networkInterface.Speed;
            return speed < 0 ? 0 : speed;
        }
        catch (Exception exception) when (exception is NetworkInformationException or PlatformNotSupportedException)
        {
            return 0;
        }
    }

    private static string? FormatMac(PhysicalAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes.Length == 0
            ? null
            : string.Join('-', bytes.Select(static value => value.ToString("X2", CultureInfo.InvariantCulture)));
    }
}
