using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using Killua.DevKit.Modules;
using Killua.DevKit.Mvvm;
using Windows.Networking.Connectivity;
using WinRTNetworkInformation = Windows.Networking.Connectivity.NetworkInformation;

namespace Killua.DevKit.Network;

/// <summary>
/// Watches link availability with <see cref="NetworkChange"/> and enriches the snapshot with the Windows connectivity
/// profile (internet access, metered state). Keeps the latest snapshot for synchronous consumers.
/// </summary>
[DevKitService(ServiceType = typeof(INetworkMonitor))]
public sealed class NetworkMonitor : INetworkMonitor
{
    private readonly StateObservable<NetworkStatus> _changes;
    private NetworkStatus _current;
    private bool _disposed;

    public NetworkMonitor()
    {
        _current = Capture();
        _changes = new StateObservable<NetworkStatus>(() => _current);

        NetworkChange.NetworkAddressChanged += OnAddressChanged;
        NetworkChange.NetworkAvailabilityChanged += OnAvailabilityChanged;
    }

    public NetworkStatus Current => _current;

    public IDisposable Subscribe(IObserver<NetworkStatus> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        return _changes.Subscribe(observer);
    }

    public void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        var next = Capture();
        if (Equals(next, _current))
        {
            return;
        }

        _current = next;
        _changes.Publish(next);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        NetworkChange.NetworkAddressChanged -= OnAddressChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnAvailabilityChanged;
    }

    private void OnAddressChanged(object? sender, EventArgs args) => Refresh();

    private void OnAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs args) => Refresh();

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "WinRT network APIs surface failures as COMException.")]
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
            return networkInterface.Speed;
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
