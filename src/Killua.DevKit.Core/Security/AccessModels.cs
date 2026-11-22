namespace Killua.DevKit.Security;

public enum AccessResource
{
    File,
    Directory,
    Registry,
    Network,
    Process
}

public enum AccessFailure
{
    None,
    NotFound,
    AccessDenied,
    ReadOnly,
    Unknown
}

/// <summary>Thrown when an OS resource cannot be accessed with the current token.</summary>
public sealed class DevKitAccessDeniedException : Exception
{
    public DevKitAccessDeniedException(
        AccessResource resource,
        string path,
        bool requiresElevation = false,
        string? message = null,
        Exception? innerException = null)
        : base(message ?? $"Access denied to {resource} '{path}'.", innerException)
    {
        Resource = resource;
        Path = path;
        RequiresElevation = requiresElevation;
    }

    public AccessResource Resource { get; }

    public string Path { get; }

    public bool RequiresElevation { get; }
}

public sealed record AccessReport(
    AccessResource Resource,
    string Path,
    bool Exists,
    bool CanRead,
    bool CanWrite,
    bool CanDelete,
    AccessFailure Failure,
    Exception? Error = null)
{
    public bool IsSuccess => Failure == AccessFailure.None;
}
