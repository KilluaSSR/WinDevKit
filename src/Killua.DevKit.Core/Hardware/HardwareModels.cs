using System.Runtime.InteropServices;

namespace Killua.DevKit.Hardware;

/// <summary>
/// Categorizes built-in Windows power schemes.
/// </summary>
public enum StandardPowerScheme
{
    Balanced,
    PowerSaver,
    HighPerformance,
    UltimatePerformance,
    Custom
}

/// <summary>
/// Snapshot of a mounted fixed or removable storage volume.
/// </summary>
public sealed record StorageVolumeInfo(
    string RootPath,
    string VolumeLabel,
    string FileSystem,
    DriveType Kind,
    ulong TotalBytes,
    ulong FreeBytes,
    ulong UsedBytes,
    double UsagePercent);

/// <summary>
/// Snapshot of battery charge, AC line state, and active Windows power scheme.
/// </summary>
public sealed record PowerStatusInfo(
    bool HasBattery,
    bool IsAcOnline,
    bool IsCharging,
    bool IsBatterySaverOn,
    int ChargePercent,
    TimeSpan? EstimatedRemaining,
    Guid? ActivePowerSchemeId,
    StandardPowerScheme ActiveSchemeKind);

/// <summary>
/// Represents a selectable Windows power scheme entry.
/// </summary>
public sealed record PowerSchemeOption(
    Guid SchemeId,
    StandardPowerScheme Kind,
    bool IsActive);

/// <summary>
/// Cohesive point-in-time snapshot of CPU, memory, storage volumes, power, and OS build metrics.
/// </summary>
public sealed record SystemSnapshot(
    string MachineName,
    string OsProductName,
    string OsDisplayVersion,
    int OsBuildNumber,
    int OsUpdateBuildRevision,
    Architecture OsArchitecture,
    TimeSpan Uptime,
    string CpuModelName,
    int LogicalProcessors,
    int BaseClockMhz,
    double CpuUsagePercent,
    uint ProcessCount,
    uint ThreadCount,
    uint HandleCount,
    ulong TotalMemoryBytes,
    ulong UsedMemoryBytes,
    ulong AvailableMemoryBytes,
    ulong CommitTotalBytes,
    ulong CommitLimitBytes,
    ulong SystemCacheBytes,
    double MemoryUsagePercent,
    StorageVolumeInfo[] Volumes,
    PowerStatusInfo Power,
    DateTimeOffset CapturedAt);
