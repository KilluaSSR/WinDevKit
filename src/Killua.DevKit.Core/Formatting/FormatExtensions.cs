using System.Globalization;

namespace Killua.DevKit.Formatting;

/// <summary>
/// Human-readable formatting extension members for unsigned byte quantities.
/// </summary>
public static class UnsignedByteFormatExtensions
{
    extension(ulong bytes)
    {
        /// <summary>Gets the byte count expressed in gibibytes (GiB).</summary>
        public double Gibibytes => bytes / (1024d * 1024d * 1024d);

        /// <summary>Gets the byte count expressed in mebibytes (MiB).</summary>
        public double Mebibytes => bytes / (1024d * 1024d);

        /// <summary>Formats a raw byte count into a compact human-readable storage string.</summary>
        public string ToByteSizeString() => bytes switch
        {
            >= 1UL << 40 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)(1UL << 40):F2} TB"),
            >= 1UL << 30 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)(1UL << 30):F1} GB"),
            >= 1UL << 20 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)(1UL << 20):F1} MB"),
            >= 1UL << 10 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)(1UL << 10):F0} KB"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{bytes} B")
        };
    }
}

/// <summary>
/// Human-readable formatting extension members for signed byte quantities.
/// </summary>
public static class SignedByteFormatExtensions
{
    extension(long bytes)
    {
        /// <summary>Formats a signed byte count into a compact human-readable storage string.</summary>
        public string ToByteSizeString() =>
            bytes <= 0 ? "0 B" : ((ulong)bytes).ToByteSizeString();
    }
}

/// <summary>
/// Human-readable formatting extension members for percentage metrics.
/// </summary>
public static class PercentageFormatExtensions
{
    extension(double value)
    {
        /// <summary>Clamps a percentage value to the closed [0, 100] interval.</summary>
        public double ClampPercent => Math.Clamp(value, 0d, 100d);

        /// <summary>Formats a percentage value bounded to [0, 100].</summary>
        public string ToPercentString(int decimals = 0) => decimals <= 0
            ? string.Create(CultureInfo.InvariantCulture, $"{Math.Round(Math.Clamp(value, 0d, 100d)):F0}%")
            : string.Create(CultureInfo.InvariantCulture, $"{Math.Clamp(value, 0d, 100d).ToString($"F{decimals}", CultureInfo.InvariantCulture)}%");
    }
}

/// <summary>
/// Human-readable formatting extension members for <see cref="TimeSpan"/> durations.
/// </summary>
public static class DurationFormatExtensions
{
    extension(TimeSpan span)
    {
        /// <summary>Formats a duration concisely using the specified locale (e.g. <c>zh-CN</c> vs <c>en-US</c>).</summary>
        public string ToCompactDuration(string? locale) =>
            span.ToCompactDuration(locale is not null && locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase));

        /// <summary>Formats a duration concisely for Chinese or English UI labels.</summary>
        public string ToCompactDuration(bool chinese = false)
        {
            if (span.TotalDays >= 1)
            {
                return chinese
                    ? $"{(int)span.TotalDays} 天 {span.Hours} 小时 {span.Minutes} 分"
                    : $"{(int)span.TotalDays}d {span.Hours}h {span.Minutes}m";
            }

            if (span.TotalHours >= 1)
            {
                return chinese
                    ? $"{(int)span.TotalHours} 小时 {span.Minutes} 分"
                    : $"{(int)span.TotalHours}h {span.Minutes}m";
            }

            return chinese
                ? $"{Math.Max(1, (int)span.TotalMinutes)} 分钟"
                : $"{Math.Max(1, (int)span.TotalMinutes)} min";
        }
    }
}
