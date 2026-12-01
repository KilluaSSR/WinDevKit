using System.Diagnostics.CodeAnalysis;
using Killua.DevKit.Modules;
using Killua.DevKit.Security;

namespace Killua.DevKit.Files;

/// <summary>
/// Aggregate byte size and file count measured inside a directory.
/// </summary>
public readonly record struct DirectorySizeInfo(ulong TotalBytes, int FileCount);

/// <summary>
/// Summary of an unlocked-file cleanup pass inside a directory.
/// </summary>
public readonly record struct DirectoryCleanResult(ulong FreedBytes, int DeletedFiles, int SkippedFiles);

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
            var resource = Path.EndsInDirectorySeparator(path) ? AccessResource.Directory : AccessResource.File;
            return new AccessReport(
                resource,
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
        var readOnly = TryIsReadOnly(fullPath);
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

    /// <summary>
    /// Measures total byte size and file count matching <paramref name="searchPattern"/>, skipping inaccessible entries and reparse points.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    public DirectorySizeInfo MeasureDirectory(string path, string searchPattern = "*", bool recursive = true)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return new DirectorySizeInfo(0UL, 0);
        }

        ulong total = 0;
        var count = 0;

        try
        {
            var files = Directory.EnumerateFiles(path, searchPattern, new EnumerationOptions
            {
                IgnoreInaccessible = true,
                RecurseSubdirectories = recursive,
                AttributesToSkip = FileAttributes.ReparsePoint
            });

            foreach (var file in files)
            {
                try
                {
                    var info = new FileInfo(file);
                    if (info.Exists)
                    {
                        total += (ulong)Math.Max(0L, info.Length);
                        count++;
                    }
                }
                catch (Exception)
                {
                }
            }
        }
        catch (Exception)
        {
        }

        return new DirectorySizeInfo(total, count);
    }

    /// <summary>
    /// Asynchronously measures total byte size and file count matching <paramref name="searchPattern"/>.
    /// </summary>
    public Task<DirectorySizeInfo> MeasureDirectoryAsync(
        string path,
        string searchPattern = "*",
        bool recursive = true,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => MeasureDirectory(path, searchPattern, recursive), cancellationToken);

    /// <summary>
    /// Deletes unlocked files matching <paramref name="searchPattern"/> while skipping locked/in-use files and reparse points.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    public Task<DirectoryCleanResult> CleanDirectoryAsync(
        string path,
        string searchPattern = "*",
        bool recursive = true,
        bool pruneEmptySubdirectories = true,
        CancellationToken cancellationToken = default) =>
        Task.Run(
            () =>
            {
                if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                {
                    return new DirectoryCleanResult(0UL, 0, 0);
                }

                ulong freed = 0;
                var deleted = 0;
                var skipped = 0;

                IEnumerable<string> files;
                try
                {
                    files = Directory.EnumerateFiles(path, searchPattern, new EnumerationOptions
                    {
                        IgnoreInaccessible = true,
                        RecurseSubdirectories = recursive,
                        AttributesToSkip = FileAttributes.ReparsePoint
                    });
                }
                catch (Exception)
                {
                    return new DirectoryCleanResult(0UL, 0, 0);
                }

                foreach (var file in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var info = new FileInfo(file);
                        var length = info.Exists ? (ulong)Math.Max(0L, info.Length) : 0UL;
                        info.Delete();
                        freed += length;
                        deleted++;
                    }
                    catch (Exception)
                    {
                        skipped++;
                    }
                }

                if (recursive && pruneEmptySubdirectories)
                {
                    PruneEmptyDirectories(path);
                }

                return new DirectoryCleanResult(freed, deleted, skipped);
            },
            cancellationToken);

    [SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    private static void PruneEmptyDirectories(string rootDir)
    {
        try
        {
            foreach (var subDir in Directory.GetDirectories(rootDir))
            {
                PruneEmptyDirectories(subDir);
                if (!Directory.EnumerateFileSystemEntries(subDir).Any())
                {
                    Directory.Delete(subDir, recursive: false);
                }
            }
        }
        catch (Exception)
        {
        }
    }

    private static bool TryIsReadOnly(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            return false;
        }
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
