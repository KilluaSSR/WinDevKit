using System.Runtime.InteropServices;
using Killua.DevKit.Modules;
using Killua.DevKit.Registry;

namespace Killua.DevKit.Hardware;

/// <summary>
/// Samples low-overhead native Windows hardware and operating system telemetry.
/// </summary>
public interface ISystemMonitor
{
    /// <summary>Gets total installed physical RAM in kilobytes.</summary>
    ulong InstalledMemoryKb { get; }

    /// <summary>Captures a point-in-time snapshot of CPU, memory, storage volumes, battery, and OS state.</summary>
    SystemSnapshot Capture();
}

/// <summary>
/// Default Win32 implementation of <see cref="ISystemMonitor"/>.
/// </summary>
[DevKitService(ServiceType = typeof(ISystemMonitor))]
public sealed class SystemMonitor : ISystemMonitor
{
    private static readonly RegistryPath s_cpu0Key =
        RegistryPath.LocalMachine64(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");

    private static readonly RegistryPath s_ntCurrentVersionKey =
        RegistryPath.LocalMachine64(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");

    private readonly Lock _cpuLock = new();
    private ulong _prevIdleTicks;
    private ulong _prevTotalTicks;
    private double _lastCpuPercent;

    private readonly string _cpuName;
    private readonly int _baseClockMhz;
    private readonly string _osProductName;
    private readonly string _osDisplayVersion;
    private readonly int _osUbr;

    public SystemMonitor(RegistryService registry)
    {
        _cpuName = (registry.Read<string>(s_cpu0Key, "ProcessorNameString", RuntimeInformation.ProcessArchitecture.ToString()) ?? "Processor")
            .Trim();
        _baseClockMhz = registry.Read<int>(s_cpu0Key, "~MHz", 0);

        var rawProduct = registry.Read<string>(s_ntCurrentVersionKey, "ProductName", "Windows") ?? "Windows";
        var buildNumber = Environment.OSVersion.Version.Build;
        // Windows 11 retains "Windows 10" in the legacy ProductName value for compatibility; normalize builds >= 22000.
        _osProductName = buildNumber >= 22000
            ? rawProduct.Replace("Windows 10", "Windows 11", StringComparison.OrdinalIgnoreCase)
            : rawProduct;
        _osDisplayVersion = registry.Read<string>(s_ntCurrentVersionKey, "DisplayVersion", string.Empty) ?? string.Empty;
        _osUbr = registry.Read<int>(s_ntCurrentVersionKey, "UBR", 0);

        PrimeCpuBaseline();
    }

    public ulong InstalledMemoryKb => ReadInstalledMemoryKb();

    /// <summary>Reads total installed physical memory in kilobytes directly via Win32.</summary>
    public static ulong ReadInstalledMemoryKb()
    {
        var mem = new NativeHardwareInterop.MemoryStatusEx
        {
            Length = (uint)Marshal.SizeOf<NativeHardwareInterop.MemoryStatusEx>()
        };

        return NativeHardwareInterop.GlobalMemoryStatusEx(ref mem)
            ? mem.TotalPhys / 1024UL
            : 8UL * 1024UL * 1024UL;
    }

    public SystemSnapshot Capture()
    {
        var cpuPercent = SampleCpuPercent();

        var mem = new NativeHardwareInterop.MemoryStatusEx
        {
            Length = (uint)Marshal.SizeOf<NativeHardwareInterop.MemoryStatusEx>()
        };
        _ = NativeHardwareInterop.GlobalMemoryStatusEx(ref mem);
        var totalMem = mem.TotalPhys;
        var availMem = Math.Min(mem.AvailPhys, totalMem);
        var usedMem = totalMem >= availMem ? totalMem - availMem : 0UL;
        var memPercent = totalMem > 0 ? (usedMem * 100d) / totalMem : mem.MemoryLoad;

        uint processCount = 0;
        uint threadCount = 0;
        uint handleCount = 0;
        ulong commitTotal = 0;
        ulong commitLimit = 0;
        ulong systemCache = 0;

        if (NativeHardwareInterop.GetPerformanceInfo(
                out var perf,
                (uint)Marshal.SizeOf<NativeHardwareInterop.PerformanceInformation>()))
        {
            var pageSize = (ulong)perf.PageSize;
            processCount = perf.ProcessCount;
            threadCount = perf.ThreadCount;
            handleCount = perf.HandleCount;
            commitTotal = (ulong)perf.CommitTotal * pageSize;
            commitLimit = (ulong)perf.CommitLimit * pageSize;
            systemCache = (ulong)perf.SystemCache * pageSize;
        }

        return new SystemSnapshot(
            MachineName: Environment.MachineName,
            OsProductName: _osProductName,
            OsDisplayVersion: _osDisplayVersion,
            OsBuildNumber: Environment.OSVersion.Version.Build,
            OsUpdateBuildRevision: _osUbr,
            OsArchitecture: RuntimeInformation.OSArchitecture,
            Uptime: TimeSpan.FromMilliseconds(Environment.TickCount64),
            CpuModelName: _cpuName,
            LogicalProcessors: Environment.ProcessorCount,
            BaseClockMhz: _baseClockMhz,
            CpuUsagePercent: cpuPercent,
            ProcessCount: processCount,
            ThreadCount: threadCount,
            HandleCount: handleCount,
            TotalMemoryBytes: totalMem,
            UsedMemoryBytes: usedMem,
            AvailableMemoryBytes: availMem,
            CommitTotalBytes: commitTotal,
            CommitLimitBytes: commitLimit,
            SystemCacheBytes: systemCache,
            MemoryUsagePercent: memPercent,
            Volumes: ReadStorageVolumes(),
            Power: ReadPowerStatus(),
            CapturedAt: DateTimeOffset.Now);
    }

    private void PrimeCpuBaseline()
    {
        if (NativeHardwareInterop.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            lock (_cpuLock)
            {
                _prevIdleTicks = idle.ToUInt64();
                _prevTotalTicks = kernel.ToUInt64() + user.ToUInt64();
            }
        }
    }

    private double SampleCpuPercent()
    {
        if (!NativeHardwareInterop.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            return _lastCpuPercent;
        }

        var idleNow = idle.ToUInt64();
        var totalNow = kernel.ToUInt64() + user.ToUInt64();

        lock (_cpuLock)
        {
            var totalDelta = totalNow >= _prevTotalTicks ? totalNow - _prevTotalTicks : 0UL;
            var idleDelta = idleNow >= _prevIdleTicks ? idleNow - _prevIdleTicks : 0UL;

            _prevIdleTicks = idleNow;
            _prevTotalTicks = totalNow;

            if (totalDelta < 10_000UL)
            {
                return _lastCpuPercent;
            }

            var busy = totalDelta > idleDelta ? totalDelta - idleDelta : 0UL;
            _lastCpuPercent = Math.Clamp((busy * 100d) / totalDelta, 0d, 100d);
            return _lastCpuPercent;
        }
    }

    private static StorageVolumeInfo[] ReadStorageVolumes()
    {
        var results = new List<StorageVolumeInfo>();

        foreach (var drive in DriveInfo.GetDrives())
        {
            if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable) || !drive.IsReady)
            {
                continue;
            }

            try
            {
                var total = (ulong)Math.Max(0L, drive.TotalSize);
                var free = (ulong)Math.Max(0L, drive.AvailableFreeSpace);
                var used = total >= free ? total - free : 0UL;
                var pct = total > 0 ? (used * 100d) / total : 0d;

                results.Add(new StorageVolumeInfo(
                    RootPath: drive.Name.TrimEnd('\\'),
                    VolumeLabel: drive.VolumeLabel,
                    FileSystem: drive.DriveFormat,
                    Kind: drive.DriveType,
                    TotalBytes: total,
                    FreeBytes: free,
                    UsedBytes: used,
                    UsagePercent: pct));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        return [.. results];
    }

    private static PowerStatusInfo ReadPowerStatus()
    {
        var activeGuid = NativeHardwareInterop.TryGetActivePowerSchemeGuid();
        var schemeKind = PowerManager.ClassifyScheme(activeGuid);

        if (!NativeHardwareInterop.GetSystemPowerStatus(out var raw))
        {
            return new PowerStatusInfo(
                HasBattery: false,
                IsAcOnline: true,
                IsCharging: false,
                IsBatterySaverOn: false,
                ChargePercent: 100,
                EstimatedRemaining: null,
                ActivePowerSchemeId: activeGuid,
                ActiveSchemeKind: schemeKind);
        }

        var hasBattery = (raw.BatteryFlag & 128) == 0 && raw.BatteryFlag != 255;
        var acOnline = raw.ACLineStatus == 1 || !hasBattery;
        var isCharging = hasBattery && ((raw.BatteryFlag & 8) != 0 || (acOnline && raw.BatteryLifePercent < 100));
        var isSaver = raw.SystemStatusFlag == 1;
        var percent = hasBattery && raw.BatteryLifePercent <= 100 ? (int)raw.BatteryLifePercent : 100;
        TimeSpan? remaining = hasBattery && raw.BatteryLifeTime > 0
            ? TimeSpan.FromSeconds(raw.BatteryLifeTime)
            : null;

        return new PowerStatusInfo(
            HasBattery: hasBattery,
            IsAcOnline: acOnline,
            IsCharging: isCharging,
            IsBatterySaverOn: isSaver,
            ChargePercent: percent,
            EstimatedRemaining: remaining,
            ActivePowerSchemeId: activeGuid,
            ActiveSchemeKind: schemeKind);
    }
}
