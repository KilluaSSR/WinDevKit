namespace Killua.DevKit.Modules;

public interface IDevKitEnvironment
{
    string AppId { get; }

    string AppName { get; }

    Version Version { get; }

    /// <summary>Writable per-user directory owned by the app.</summary>
    string DataDirectory { get; }

    /// <summary>True when the process runs with MSIX package identity.</summary>
    bool IsPackaged { get; }
}

public sealed record DevKitEnvironment : IDevKitEnvironment
{
    public required string AppId { get; init; }

    public required string AppName { get; init; }

    public required Version Version { get; init; }

    public required string DataDirectory { get; init; }

    public bool IsPackaged { get; init; }

    public static string GetDefaultDataDirectory(string appId) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), appId);
}
