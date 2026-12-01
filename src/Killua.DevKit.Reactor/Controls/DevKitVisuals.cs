using System.Globalization;
using System.Text;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Reactor.Controls;

/// <summary>
/// Semantic visual tone for pill badges and status indicators.
/// </summary>
public enum BadgeTone
{
    Neutral,
    Accent,
    Success,
    Caution,
    Critical
}

/// <summary>
/// Reusable vector gauges, sparklines, Fluent icon helpers, and semantic status pills for Reactor components.
/// </summary>
public static class DevKitVisuals
{
    private const string FluentIconsFont = "Segoe Fluent Icons";

    /// <summary>
    /// Renders a Segoe Fluent Icons glyph using a <see cref="TextBlockElement"/> so foreground theme brushes apply cleanly.
    /// </summary>
    public static TextBlockElement Glyph(string glyph, double fontSize, ThemeRef foreground) =>
        TextBlock(glyph)
            .FontFamily(FluentIconsFont)
            .FontSize(fontSize)
            .Foreground(foreground);

    /// <summary>
    /// Renders a rounded square tile housing a Fluent glyph with semantic active/subtle tinting.
    /// </summary>
    public static BorderElement IconTile(
        string glyph,
        bool highlighted = true,
        double tileSize = 38,
        double iconSize = 18,
        double cornerRadius = 8) =>
        Border(
            Glyph(
                    glyph,
                    iconSize,
                    highlighted ? Theme.AccentText : Theme.SecondaryText)
                .HAlign(HorizontalAlignment.Center)
                .VAlign(VerticalAlignment.Center))
            .Size(tileSize, tileSize)
            .CornerRadius(cornerRadius)
            .Background(highlighted ? Theme.SystemAttentionBackground : Theme.SubtleFill);

    /// <summary>
    /// Renders a pill badge with custom foreground and background theme brushes.
    /// </summary>
    public static BorderElement PillBadge(string text, ThemeRef foreground, ThemeRef background) =>
        Border(
            Caption(text)
                .SemiBold()
                .Foreground(foreground))
            .Padding(8, 3)
            .CornerRadius(6)
            .Background(background);

    /// <summary>
    /// Renders a semantic pill badge for status labels, metadata tags, or privilege indicators.
    /// </summary>
    public static BorderElement Badge(string text, BadgeTone tone = BadgeTone.Neutral) => tone switch
    {
        BadgeTone.Accent => PillBadge(text, Theme.AccentText, Theme.SystemAttentionBackground),
        BadgeTone.Success => PillBadge(text, Theme.SystemSuccess, Theme.SystemSuccessBackground),
        BadgeTone.Caution => PillBadge(text, Theme.SystemCaution, Theme.SystemCautionBackground),
        BadgeTone.Critical => PillBadge(text, Theme.SystemCritical, Theme.SystemCriticalBackground),
        _ => PillBadge(text, Theme.SecondaryText, Theme.SubtleFill)
    };

    public static BorderElement NeutralBadge(string text) => Badge(text, BadgeTone.Neutral);

    public static BorderElement AccentBadge(string text) => Badge(text, BadgeTone.Accent);

    public static BorderElement SuccessBadge(string text) => Badge(text, BadgeTone.Success);

    public static BorderElement CautionBadge(string text) => Badge(text, BadgeTone.Caution);

    public static BorderElement CriticalBadge(string text) => Badge(text, BadgeTone.Critical);

    /// <summary>
    /// Renders a 240-degree circular arc gauge with load-adaptive semantic stroke coloring.
    /// </summary>
    public static Element ArcGauge(
        double percent,
        string headline,
        string sublabel,
        double size = 112,
        double strokeThickness = 9)
    {
        var clamped = Math.Clamp(percent, 0d, 100d);
        var radius = (size - strokeThickness) / 2d - 2d;
        var center = size / 2d;

        var trackPath = BuildArcPath(center, center, radius, 150d, 240d);
        var valueSweep = Math.Max(1.5d, 240d * (clamped / 100d));
        var valuePath = BuildArcPath(center, center, radius, 150d, valueSweep);

        var trackBrush = ThemeResource.Brush("ControlStrongStrokeColorDisabledBrush");
        var activeBrush = ResolveLoadBrush(clamped);

        return Grid(
            columns: [GridSize.Px(size)],
            rows: [GridSize.Px(size)],
            (Path2D() with { PathDataString = trackPath })
                .Stroke(trackBrush)
                .StrokeThickness(strokeThickness)
                .StrokeStartLineCap(PenLineCap.Round)
                .StrokeEndLineCap(PenLineCap.Round)
                .Grid(0, 0),
            When(
                clamped > 0.2d,
                () => (Path2D() with { PathDataString = valuePath })
                    .Stroke(activeBrush)
                    .StrokeThickness(strokeThickness)
                    .StrokeStartLineCap(PenLineCap.Round)
                    .StrokeEndLineCap(PenLineCap.Round)
                    .Grid(0, 0)),
            VStack(
                1,
                Subtitle(headline)
                    .Bold()
                    .HAlign(HorizontalAlignment.Center),
                Caption(sublabel)
                    .Foreground(Theme.SecondaryText)
                    .HAlign(HorizontalAlignment.Center))
                .VAlign(VerticalAlignment.Center)
                .HAlign(HorizontalAlignment.Center)
                .Margin(0, 6, 0, 0)
                .Grid(0, 0))
            .Size(size, size);
    }

    /// <summary>
    /// Renders a filled area + smooth rounded polyline sparkline normalized to 0..100%.
    /// </summary>
    public static Element SparklineChart(
        IReadOnlyList<double> samples,
        double width = 260,
        double height = 46,
        double currentLoad = 0)
    {
        if (samples.Count < 2)
        {
            return Border(
                Caption("—")
                    .Foreground(Theme.TertiaryText)
                    .HAlign(HorizontalAlignment.Center)
                    .VAlign(VerticalAlignment.Center))
                .Size(width, height)
                .CornerRadius(6)
                .Background(Theme.SubtleFill);
        }

        var strokeBrush = ResolveLoadBrush(currentLoad);
        var (areaData, lineData) = BuildSparklinePaths(samples, width, height);

        return Border(
            Grid(
                columns: [GridSize.Px(width)],
                rows: [GridSize.Px(height)],
                (Path2D() with { PathDataString = areaData })
                    .Fill(strokeBrush)
                    .Opacity(0.16)
                    .Grid(0, 0),
                (Path2D() with { PathDataString = lineData })
                    .Stroke(strokeBrush)
                    .StrokeThickness(1.8)
                    .StrokeLineJoin(PenLineJoin.Round)
                    .StrokeStartLineCap(PenLineCap.Round)
                    .StrokeEndLineCap(PenLineCap.Round)
                    .Grid(0, 0)))
            .Size(width, height)
            .CornerRadius(6)
            .Background(Theme.SubtleFill);
    }

    private static Brush ResolveLoadBrush(double percent) => percent switch
    {
        >= 88d => ThemeResource.Brush("SystemFillColorCriticalBrush"),
        >= 70d => ThemeResource.Brush("SystemFillColorCautionBrush"),
        _ => ThemeResource.Brush("AccentFillColorDefaultBrush")
    };

    private static string BuildArcPath(double cx, double cy, double r, double startAngleDeg, double sweepDeg)
    {
        var clampedSweep = Math.Clamp(sweepDeg, 0.1d, 359.9d);
        var (x0, y0) = PolarPoint(cx, cy, r, startAngleDeg);
        var (x1, y1) = PolarPoint(cx, cy, r, startAngleDeg + clampedSweep);
        var largeArc = clampedSweep > 180d ? 1 : 0;

        return string.Create(
            CultureInfo.InvariantCulture,
            $"M {x0:F2},{y0:F2} A {r:F2},{r:F2} 0 {largeArc} 1 {x1:F2},{y1:F2}");
    }

    private static (double X, double Y) PolarPoint(double cx, double cy, double r, double angleDeg)
    {
        var rad = angleDeg * (Math.PI / 180d);
        return (cx + r * Math.Cos(rad), cy + r * Math.Sin(rad));
    }

    private static (string AreaPath, string LinePath) BuildSparklinePaths(
        IReadOnlyList<double> samples,
        double width,
        double height)
    {
        var count = samples.Count;
        const double padY = 4d;
        var usableH = Math.Max(4d, height - padY * 2d);

        var lineSb = new StringBuilder(count * 16);
        var areaSb = new StringBuilder(count * 16 + 32);

        var lastX = width;

        for (var i = 0; i < count; i++)
        {
            var x = count == 1 ? width : (i * width) / (count - 1);
            var norm = Math.Clamp(samples[i], 0d, 100d) / 100d;
            var y = height - padY - (norm * usableH);
            lastX = x;

            if (i == 0)
            {
                lineSb.Append(CultureInfo.InvariantCulture, $"M {x:F1},{y:F1}");
                areaSb.Append(CultureInfo.InvariantCulture, $"M 0,{height:F1} L {x:F1},{y:F1}");
            }
            else
            {
                lineSb.Append(CultureInfo.InvariantCulture, $" L {x:F1},{y:F1}");
                areaSb.Append(CultureInfo.InvariantCulture, $" L {x:F1},{y:F1}");
            }
        }

        areaSb.Append(CultureInfo.InvariantCulture, $" L {lastX:F1},{height:F1} Z");
        return (areaSb.ToString(), lineSb.ToString());
    }
}
