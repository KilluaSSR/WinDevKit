using System.Diagnostics.CodeAnalysis;
using Killua.DevKit.Modules;
using Killua.DevKit.Security;

namespace Killua.DevKit.Files;

/// <summary>
/// File and directory access probes. Use this before writing to Program Files, Windows, or other protected locations so
/// permission failures surface as a structured report instead of an exception deep in an operation.
/// </summary>
[DevKitService]
[SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Registered as a DI service.")]
public sealed class FileSystemService
{
    public AccessReport Probe(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = Path.GetFullPath(path);
        var isDirectory = Directory.Exists(fullPath);
        var isFile = File.Exists(fullPath);

        if (!isDirectory && !isFile)
        {
            var parent = FindExistingParent(fullPath);
            Exception? writeError = null;
            var canWrite = parent is not null && TryProbeWriteDirectory(parent, out writeError);
            return new AccessReport(
                AccessResource.File,
                fullPath,
                Exists: false,
                CanRead: false,
                CanWrite: canWrite,
                CanDelete: false,
                canWrite ? AccessFailure.NotFound : AccessFailure.AccessDenied,
                writeError);
        }

        if (isDirectory)
        {
            var canRead = TryProbeReadDirectory(fullPath, out var readError);
            var canWrite = TryProbeWriteDirectory(fullPath, out var writeError);
            return new AccessReport(
                AccessResource.Directory,
                fullPath,
                Exists: true,
                canRead,
                canWrite,
                CanDelete: canWrite,
                canRead && canWrite ? AccessFailure.None : AccessFailure.AccessDenied,
                readError ?? writeError);
        }

        var fileCanRead = TryProbeFile(fullPath, FileAccess.Read, out var fileReadError);
        var fileCanWrite = TryProbeFile(fullPath, FileAccess.Write, out var fileWriteError);
        var readOnly = (File.GetAttributes(fullPath) & FileAttributes.ReadOnly) != 0;
        var canDelete = fileCanWrite && !readOnly;

        return new AccessReport(
            AccessResource.File,
            fullPath,
            Exists: true,
            fileCanRead,
            fileCanWrite,
            canDelete,
            fileCanRead && fileCanWrite ? AccessFailure.None : AccessFailure.AccessDenied,
            fileReadError ?? fileWriteError);
    }

    public bool CanRead(string path) => Probe(path).CanRead;

    public bool CanWrite(string path) => Probe(path).CanWrite;

    public bool CanDelete(string path) => Probe(path).CanDelete;

    public void EnsureDirectory(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            throw Denied(AccessResource.Directory, path, exception);
        }
    }

    public void EnsureWriteAccess(string path)
    {
        var report = Probe(path);
        if (report.CanWrite)
        {
            return;
        }

        throw Denied(report.Resource, report.Path, report.Error);
    }

    private static bool TryProbeFile(string path, FileAccess access, out Exception? error)
    {
        try
        {
            using var handle = File.OpenHandle(
                path,
                FileMode.Open,
                access,
                FileShare.ReadWrite | FileShare.Delete);
            error = null;
            return true;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            error = exception;
            return false;
        }
    }

    private static bool TryProbeReadDirectory(string path, out Exception? error)
    {
        try
        {
            using var enumerator = Directory
                .EnumerateFileSystemEntries(path, "*", new EnumerationOptions { IgnoreInaccessible = false })
                .GetEnumerator();
            _ = enumerator.MoveNext();
            error = null;
            return true;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            error = exception;
            return false;
        }
    }

    private static bool TryProbeWriteDirectory(string path, out Exception? error)
    {
        var probe = Path.Combine(path, $".devkit-{Guid.NewGuid():N}.tmp");
        try
        {
            using var stream = new FileStream(
                probe,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 1,
                FileOptions.DeleteOnClose);
            error = null;
            return true;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            error = exception;
            return false;
        }
        finally
        {
            try
            {
                File.Delete(probe);
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
            {
            }
        }
    }

    private static string? FindExistingParent(string path)
    {
        var directory = Path.GetDirectoryName(path);
        while (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return directory;
    }

    private static DevKitAccessDeniedException Denied(AccessResource resource, string path, Exception? error) =>
        new(
            resource,
            path,
            Elevation.RequiresElevation,
            $"Access denied to {resource} '{path}'.",
            error);
}
