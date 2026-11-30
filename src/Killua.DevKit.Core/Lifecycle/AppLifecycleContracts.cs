using System.ComponentModel;
using System.Text;

namespace Killua.DevKit.Lifecycle;

public enum AppActivationKind
{
    Launch,
    File,
    Protocol,
    StartupTask,
    Notification
}

public sealed record AppActivation(
    AppActivationKind Kind,
    string Arguments,
    IReadOnlyList<string> CommandLineArgs,
    Uri? ProtocolUri,
    IReadOnlyList<string> Files,
    bool IsRedirected,
    DateTimeOffset Timestamp)
{
    public static AppActivation FromCommandLine(string[]? args = null, bool isRedirected = false)
    {
        var tokens = args ?? Environment.GetCommandLineArgs();
        var payload = tokens.Length > 1 ? [.. tokens.Skip(1)] : Array.Empty<string>();
        var raw = string.Join(' ', payload);
        return CreateFromTokens(payload, raw, tokens, isRedirected);
    }

    public static AppActivation FromArgumentString(string? arguments, bool isRedirected = false)
    {
        var raw = arguments ?? string.Empty;
        var payload = TokenizeArguments(raw);
        string[] tokens = payload.Length == 0 ? [] : ["app", .. payload];
        return CreateFromTokens(payload, raw, tokens, isRedirected);
    }

    private static AppActivation CreateFromTokens(
        string[] payload,
        string raw,
        IReadOnlyList<string> tokens,
        bool isRedirected)
    {
        if (payload.Length == 1 &&
            Uri.TryCreate(payload[0], UriKind.Absolute, out var uri) &&
            !uri.IsFile &&
            !string.Equals(uri.Scheme, "http", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
        {
            return new AppActivation(
                AppActivationKind.Protocol,
                raw,
                tokens,
                uri,
                [],
                isRedirected,
                DateTimeOffset.Now);
        }

        var existingFiles = payload.Where(File.Exists).ToArray();
        if (existingFiles.Length > 0)
        {
            return new AppActivation(
                AppActivationKind.File,
                raw,
                tokens,
                null,
                existingFiles,
                isRedirected,
                DateTimeOffset.Now);
        }

        return new AppActivation(
            AppActivationKind.Launch,
            raw,
            tokens,
            null,
            [],
            isRedirected,
            DateTimeOffset.Now);
    }

    internal static string[] TokenizeArguments(string arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments))
        {
            return [];
        }

        var result = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        foreach (var ch in arguments)
        {
            if (ch == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (!inQuotes && char.IsWhiteSpace(ch))
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            current.Append(ch);
        }

        if (current.Length > 0)
        {
            result.Add(current.ToString());
        }

        return [.. result];
    }
}

public interface IAppLifecycle : INotifyPropertyChanged
{
    AppActivation InitialActivation { get; }

    AppActivation LatestActivation { get; }

    bool IsSingleInstance { get; }

    bool IsWindowActive { get; }

    CancellationToken StoppingToken { get; }

    event EventHandler<AppActivation>? Activated;

    event EventHandler<bool>? WindowActivationChanged;

    event EventHandler? Stopping;

    IDisposable SubscribeActivation(Action<AppActivation> handler, bool replayLatest = true);
}

public interface IAppLifecycleHandler
{
    ValueTask OnStartingAsync(AppActivation activation, CancellationToken cancellationToken) =>
        ValueTask.CompletedTask;

    ValueTask OnActivatedAsync(AppActivation activation, CancellationToken cancellationToken) =>
        ValueTask.CompletedTask;

    ValueTask OnStoppingAsync(CancellationToken cancellationToken) =>
        ValueTask.CompletedTask;
}
