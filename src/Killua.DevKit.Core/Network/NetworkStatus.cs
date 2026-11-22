using System.Net;
using System.Net.NetworkInformation;

namespace Killua.DevKit.Network;

public sealed record NetworkInterfaceInfo(
    string Id,
    string Name,
    string Description,
    NetworkInterfaceType Type,
    OperationalStatus Status,
    long Speed,
    bool SupportsIPv4,
    bool SupportsIPv6,
    IReadOnlyList<IPAddress> Addresses,
    IReadOnlyList<IPAddress> Gateways,
    IReadOnlyList<IPAddress> DnsServers,
    string? MacAddress);

/// <summary>
/// Snapshot of the current network. <see cref="IsConnected"/> means a usable interface exists;
/// <see cref="HasInternet"/> is reported by the Windows connectivity profile.
/// </summary>
public sealed record NetworkStatus(
    bool IsConnected,
    bool? HasInternet,
    bool? IsMetered,
    string? ConnectionProfileName,
    IReadOnlyList<NetworkInterfaceInfo> Interfaces,
    DateTimeOffset CapturedAt)
{
    public bool IsOnline => IsConnected && HasInternet == true;
}
