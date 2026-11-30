using System.Globalization;
using Killua.DevKit.Lifecycle;

namespace Killua.DevKit.Gallery.Services;

public sealed class WorkbenchLifecycleTracker : IAppLifecycleHandler
{
    private readonly Lock _gate = new();
    private readonly List<string> _timeline = [];

    public IReadOnlyList<string> Snapshot()
    {
        lock (_gate)
        {
            return [.. _timeline];
        }
    }

    public ValueTask OnStartingAsync(AppActivation activation, CancellationToken cancellationToken)
    {
        Record("OnStartingAsync", activation);
        return ValueTask.CompletedTask;
    }

    public ValueTask OnActivatedAsync(AppActivation activation, CancellationToken cancellationToken)
    {
        Record("OnActivatedAsync", activation);
        return ValueTask.CompletedTask;
    }

    public ValueTask OnStoppingAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _timeline.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"[{DateTimeOffset.Now:HH:mm:ss}] OnStoppingAsync"));
        }

        return ValueTask.CompletedTask;
    }

    private void Record(string stage, AppActivation activation)
    {
        var detail = string.IsNullOrWhiteSpace(activation.Arguments) ? "-" : activation.Arguments;
        lock (_gate)
        {
            _timeline.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"[{activation.Timestamp:HH:mm:ss}] {stage}: kind={activation.Kind}, redirected={activation.IsRedirected}, args={detail}"));
        }
    }
}
