using Killua.DevKit.Threading;
using Microsoft.UI.Reactor;

namespace Killua.DevKit.Reactor.Platform;

internal sealed class ReactorUiDispatcher : IUiDispatcher
{
    public bool HasThreadAccess =>
        ReactorApp.UIDispatcher is not { } dispatcher || dispatcher.HasThreadAccess;

    public bool TryEnqueue(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);

        if (ReactorApp.UIDispatcher is not { } dispatcher)
        {
            callback();
            return true;
        }

        if (dispatcher.HasThreadAccess)
        {
            callback();
            return true;
        }

        return dispatcher.TryEnqueue(() => callback());
    }
}
