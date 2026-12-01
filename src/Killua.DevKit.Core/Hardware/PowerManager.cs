using System.Text.RegularExpressions;
using Killua.DevKit.Modules;
using Killua.DevKit.Shell;
using Microsoft.Extensions.Logging;

namespace Killua.DevKit.Hardware;

/// <summary>
/// Queries and switches Windows power schemes and exports system battery diagnostics.
/// </summary>
public interface IPowerManager
{
    /// <summary>Gets the active Windows power scheme GUID, if available.</summary>
    Guid? GetActiveSchemeId();

    /// <summary>Lists standard Windows power schemes with their active state.</summary>
    PowerSchemeOption[] GetStandardSchemes();

    /// <summary>Activates the specified Windows power scheme, unlocking hidden built-in schemes when needed.</summary>
    Task<bool> ActivateSchemeAsync(Guid schemeId, CancellationToken cancellationToken = default);

    /// <summary>Generates an HTML battery health diagnostic report at <paramref name="outputPath"/>.</summary>
    Task<bool> ExportBatteryReportAsync(string outputPath, CancellationToken cancellationToken = default);
}

/// <summary>
/// Default Win32 / <c>powercfg</c> implementation of <see cref="IPowerManager"/>.
/// </summary>
[DevKitService(ServiceType = typeof(IPowerManager))]
public sealed partial class PowerManager(ILogger<PowerManager> logger) : IPowerManager
{
    public static readonly Guid PowerSaverSchemeId = new("a1841308-3541-4fab-bc81-f71556f20b4a");
    public static readonly Guid BalancedSchemeId = new("381b4222-f694-41f0-9685-ff5bb260df2e");
    public static readonly Guid HighPerformanceSchemeId = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    public static readonly Guid UltimatePerformanceSchemeId = new("e9a42b02-d5df-448d-aa00-03f14749eb61");

    private static readonly Regex s_guidRegex = GuidPattern();

    public Guid? GetActiveSchemeId() => NativeHardwareInterop.TryGetActivePowerSchemeGuid();

    public PowerSchemeOption[] GetStandardSchemes()
    {
        var active = GetActiveSchemeId();
        return
        [
            new(PowerSaverSchemeId, StandardPowerScheme.PowerSaver, active == PowerSaverSchemeId),
            new(BalancedSchemeId, StandardPowerScheme.Balanced, active is null || active == BalancedSchemeId),
            new(HighPerformanceSchemeId, StandardPowerScheme.HighPerformance, active == HighPerformanceSchemeId),
            new(UltimatePerformanceSchemeId, StandardPowerScheme.UltimatePerformance, active == UltimatePerformanceSchemeId)
        ];
    }

    public async Task<bool> ActivateSchemeAsync(Guid schemeId, CancellationToken cancellationToken = default)
    {
        if (NativeHardwareInterop.TrySetActivePowerScheme(schemeId))
        {
            LogActivatedPowerScheme(logger, schemeId);
            return true;
        }

        // Modern Standby systems hide High/Ultimate Performance until duplicated once via powercfg.
        var listResult = await WindowsShell.RunProcessCaptureAsync("powercfg.exe", "/list", cancellationToken).ConfigureAwait(false);
        if (listResult.ExitCode == 0 &&
            !listResult.Output.Contains(schemeId.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            var dup = await WindowsShell.RunProcessCaptureAsync("powercfg.exe", $"/duplicatescheme {schemeId:D}", cancellationToken).ConfigureAwait(false);
            if (dup.ExitCode == 0)
            {
                var match = s_guidRegex.Match(dup.Output);
                if (match.Success &&
                    Guid.TryParse(match.Value, out var createdGuid) &&
                    NativeHardwareInterop.TrySetActivePowerScheme(createdGuid))
                {
                    LogUnlockedPowerScheme(logger, createdGuid);
                    return true;
                }
            }
        }

        var setRes = await WindowsShell.RunProcessCaptureAsync("powercfg.exe", $"/setactive {schemeId:D}", cancellationToken).ConfigureAwait(false);
        return setRes.ExitCode == 0;
    }

    public async Task<bool> ExportBatteryReportAsync(string outputPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var (code, _) = await WindowsShell.RunProcessCaptureAsync(
            "powercfg.exe",
            $"/batteryreport /output \"{outputPath}\"",
            cancellationToken).ConfigureAwait(false);

        return code == 0 && File.Exists(outputPath);
    }

    public static StandardPowerScheme ClassifyScheme(Guid? schemeId) => schemeId switch
    {
        { } g when g == BalancedSchemeId => StandardPowerScheme.Balanced,
        { } g when g == PowerSaverSchemeId => StandardPowerScheme.PowerSaver,
        { } g when g == HighPerformanceSchemeId => StandardPowerScheme.HighPerformance,
        { } g when g == UltimatePerformanceSchemeId => StandardPowerScheme.UltimatePerformance,
        null => StandardPowerScheme.Balanced,
        _ => StandardPowerScheme.Custom
    };

    [GeneratedRegex(@"[0-9a-fA-F]{8}-([0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}")]
    private static partial Regex GuidPattern();

    [LoggerMessage(Level = LogLevel.Information, Message = "Activated power scheme {SchemeId}")]
    private static partial void LogActivatedPowerScheme(ILogger logger, Guid schemeId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Unlocked and activated power scheme {CreatedGuid}")]
    private static partial void LogUnlockedPowerScheme(ILogger logger, Guid createdGuid);
}
