namespace Killua.DevKit.Network;

/// <summary>Connectivity state with change notifications. Subscribe for link/profile changes.</summary>
public interface INetworkMonitor : IObservable<NetworkStatus>, IDisposable
{
    NetworkStatus Current { get; }

    void Refresh();
}
