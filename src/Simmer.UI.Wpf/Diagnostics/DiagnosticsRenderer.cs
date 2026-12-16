using System;
using SkiaSharp;

namespace Simmer.UI.Wpf.Diagnostics;

/// <summary>
/// Static renderer for cockpit-style system diagnostics gauges.
/// </summary>
public static class DiagnosticsRenderer
{
    // Colors
    private static readonly SKColor PanelBackground = new(0x1E, 0x1E, 0x23, 0xE6);
    private static readonly SKColor CpuColor = new(0x00, 0x78, 0xD4);      // Primary Blue
    private static readonly SKColor RamColor = new(0x10, 0x7C, 0x10);      // Success Green
    private static readonly SKColor AmberColor = new(0xFF, 0xB9, 0x00);    // Amber
    private static readonly SKColor NeedleColor = new(0xE5, 0x39, 0x35);   // Red needle
    private static readonly SKColor GaugeBackground = new(0x40, 0x40, 0x45);
    private static readonly SKColor TextWhite = new(0xFF, 0xFF, 0xFF);
    private static readonly SKColor TextGray = new(0xA0, 0xA0, 0xA0);

    // Layout constants
    private const float GaugeRadius = 38f;
    private const float ArcSweepDegrees = 270f;
    private const float ArcStartDegrees = 135f; // Start from lower-left

    public static void Draw(SKCanvas canvas, SKSize size, SystemMetrics metrics)
    {
        // Scale factor based on actual size vs design size (196x156)
        var scaleX = size.Width / 196f;
        var scaleY = size.Height / 156f;
        var scale = Math.Min(scaleX, scaleY);

        canvas.Save();
        canvas.Scale(scale, scale);

        DrawPanelBackground(canvas);

        // CPU gauge - left side
        DrawGauge(canvas, 55f, 70f, metrics.CpuPercent, "CPU", CpuColor);

        // RAM gauge - right side
        DrawGauge(canvas, 141f, 70f, metrics.MemoryPercent, "RAM", RamColor);

        DrawThreadCount(canvas, metrics.ThreadCount);
        DrawHeader(canvas);

        canvas.Restore();
    }

    private static void DrawPanelBackground(SKCanvas canvas)
    {
        using var paint = new SKPaint
        {
            Color = PanelBackground,
            IsAntialias = true,
            Style = SKPaintStyle.Fill
        };

        var rect = new SKRoundRect(new SKRect(4, 4, 192, 152), 8, 8);
        canvas.DrawRoundRect(rect, paint);
    }

    private static void DrawHeader(SKCanvas canvas)
    {
        using var paint = new SKPaint
        {
            Color = TextGray,
            TextSize = 11,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold)
        };

        canvas.DrawText("SYSTEM", 12, 20, paint);

        // Divider line
        using var linePaint = new SKPaint
        {
            Color = new SKColor(0x50, 0x50, 0x55),
            StrokeWidth = 1,
            IsAntialias = true
        };
        canvas.DrawLine(12, 26, 184, 26, linePaint);
    }

    private static void DrawGauge(SKCanvas canvas, float centerX, float centerY, float percent, string label, SKColor color)
    {
        percent = Math.Clamp(percent, 0, 100);

        // Draw background arc
        DrawArc(canvas, centerX, centerY, GaugeRadius, 0, ArcSweepDegrees, GaugeBackground, 6);

        // Draw fill arc
        var fillSweep = ArcSweepDegrees * (percent / 100f);
        DrawArc(canvas, centerX, centerY, GaugeRadius, 0, fillSweep, color, 6);

        // Draw tick marks
        DrawTickMarks(canvas, centerX, centerY, GaugeRadius);

        // Draw needle
        DrawNeedle(canvas, centerX, centerY, GaugeRadius - 8, percent);

        // Draw center cap
        using var capPaint = new SKPaint
        {
            Color = new SKColor(0x30, 0x30, 0x35),
            IsAntialias = true,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawCircle(centerX, centerY, 5, capPaint);

        // Draw value text
        using var valuePaint = new SKPaint
        {
            Color = TextWhite,
            TextSize = 12,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold),
            TextAlign = SKTextAlign.Center
        };
        canvas.DrawText($"{percent:F0}%", centerX, centerY + GaugeRadius + 16, valuePaint);

        // Draw label text
        using var labelPaint = new SKPaint
        {
            Color = color,
            TextSize = 10,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Normal),
            TextAlign = SKTextAlign.Center
        };
        canvas.DrawText(label, centerX, centerY + GaugeRadius + 28, labelPaint);
    }

    private static void DrawArc(SKCanvas canvas, float centerX, float centerY, float radius, float startPercent, float sweepDegrees, SKColor color, float strokeWidth)
    {
        if (sweepDegrees <= 0) return;

        using var paint = new SKPaint
        {
            Color = color,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = strokeWidth,
            StrokeCap = SKStrokeCap.Round
        };

        var rect = new SKRect(
            centerX - radius,
            centerY - radius,
            centerX + radius,
            centerY + radius);

        using var path = new SKPath();
        path.AddArc(rect, ArcStartDegrees, sweepDegrees);
        canvas.DrawPath(path, paint);
    }

    private static void DrawTickMarks(SKCanvas canvas, float centerX, float centerY, float radius)
    {
        using var paint = new SKPaint
        {
            Color = new SKColor(0x80, 0x80, 0x85),
            IsAntialias = true,
            StrokeWidth = 1
        };

        // Draw tick marks at 0%, 25%, 50%, 75%, 100%
        for (int i = 0; i <= 4; i++)
        {
            var percent = i * 25f;
            var angle = ArcStartDegrees + (ArcSweepDegrees * percent / 100f);
            var radians = angle * MathF.PI / 180f;

            var innerRadius = radius - 10;
            var outerRadius = radius - 3;

            var x1 = centerX + innerRadius * MathF.Cos(radians);
            var y1 = centerY + innerRadius * MathF.Sin(radians);
            var x2 = centerX + outerRadius * MathF.Cos(radians);
            var y2 = centerY + outerRadius * MathF.Sin(radians);

            canvas.DrawLine(x1, y1, x2, y2, paint);
        }
    }

    private static void DrawNeedle(SKCanvas canvas, float centerX, float centerY, float length, float percent)
    {
        var angle = ArcStartDegrees + (ArcSweepDegrees * percent / 100f);
        var radians = angle * MathF.PI / 180f;

        var tipX = centerX + length * MathF.Cos(radians);
        var tipY = centerY + length * MathF.Sin(radians);

        using var paint = new SKPaint
        {
            Color = NeedleColor,
            IsAntialias = true,
            StrokeWidth = 2,
            StrokeCap = SKStrokeCap.Round
        };

        canvas.DrawLine(centerX, centerY, tipX, tipY, paint);
    }

    private static void DrawThreadCount(SKCanvas canvas, int threadCount)
    {
        using var labelPaint = new SKPaint
        {
            Color = TextGray,
            TextSize = 10,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Normal)
        };

        using var valuePaint = new SKPaint
        {
            Color = AmberColor,
            TextSize = 11,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold)
        };

        canvas.DrawText("Threads:", 12, 142, labelPaint);
        canvas.DrawText(threadCount.ToString(), 60, 142, valuePaint);
    }
}
