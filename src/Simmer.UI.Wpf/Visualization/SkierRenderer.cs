using System;
using SkiaSharp;

namespace Simmer.UI.Wpf.Visualization;

/// <summary>
/// Renders skiers on the course using SkiaSharp.
/// Currently uses geometric shapes; ready for sprite-based rendering upgrade.
/// </summary>
public static class SkierRenderer
{
    // Skier colors
    private static readonly SKColor SuitColor = new(41, 98, 255);
    private static readonly SKColor SuitHighlightColor = new(255, 193, 7);
    private static readonly SKColor HelmetColor = new(50, 50, 50);
    private static readonly SKColor GogglesColor = new(255, 140, 0);
    private static readonly SKColor SkinColor = new(255, 224, 189);
    private static readonly SKColor SkiColor = new(20, 20, 20);
    private static readonly SKColor PoleColor = new(100, 100, 100);
    private static readonly SKColor GateSuitColor = new(34, 139, 34);
    private static readonly SKColor DnfMarkerColor = new(200, 30, 30);

    /// <summary>
    /// Draws a skier on course with the given parameters.
    /// </summary>
    public static void Draw(SKCanvas canvas, SKPoint position, float scale, double leanAngle, int bib, double opacity, bool isHighlighted)
    {
        if (opacity < 0.01) return;

        var alpha = (byte)(255 * opacity);

        canvas.Save();
        canvas.Translate(position.X, position.Y);
        canvas.Scale(scale);
        canvas.RotateDegrees((float)leanAngle);

        var suitColor = isHighlighted ? SuitHighlightColor.WithAlpha(alpha) : SuitColor.WithAlpha(alpha);

        // Draw skis
        DrawSkis(canvas, alpha, (float)leanAngle);

        // Draw legs
        DrawLegs(canvas, suitColor);

        // Draw torso
        DrawTorso(canvas, suitColor);

        // Draw arms and poles
        DrawArmsAndPoles(canvas, suitColor, alpha);

        // Draw head (helmet + goggles)
        DrawHead(canvas, alpha);

        // Draw bib number
        DrawBibNumber(canvas, bib, alpha);

        canvas.Restore();
    }

    /// <summary>
    /// Draws a skier standing in the start gate.
    /// </summary>
    public static void DrawInGate(SKCanvas canvas, SKPoint position, float scale, int bib, double opacity)
    {
        if (opacity < 0.01) return;

        var alpha = (byte)(255 * opacity);

        canvas.Save();
        canvas.Translate(position.X, position.Y);
        canvas.Scale(scale);

        var suitColor = GateSuitColor.WithAlpha(alpha);

        // Standing pose - draw simpler upright figure
        using var suitPaint = new SKPaint { Color = suitColor, Style = SKPaintStyle.Fill, IsAntialias = true };

        // Body (rectangle)
        canvas.DrawRoundRect(new SKRoundRect(new SKRect(-8, -25, 8, 10), 3), suitPaint);

        // Legs (two rectangles)
        canvas.DrawRect(-6, 10, 4, 15, suitPaint);
        canvas.DrawRect(2, 10, 4, 15, suitPaint);

        // Head
        using var helmetPaint = new SKPaint { Color = HelmetColor.WithAlpha(alpha), Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawCircle(0, -30, 6, helmetPaint);

        // Bib number
        DrawBibNumber(canvas, bib, alpha, yOffset: -5);

        canvas.Restore();
    }

    /// <summary>
    /// Draws a DNF marker (crash/fall indicator).
    /// </summary>
    public static void DrawDnf(SKCanvas canvas, SKPoint position, float scale, double rotation, int bib, double opacity)
    {
        if (opacity < 0.01) return;

        var alpha = (byte)(255 * opacity);

        canvas.Save();
        canvas.Translate(position.X, position.Y);
        canvas.Scale(scale);
        canvas.RotateDegrees((float)rotation);

        // Red X marker
        using var markerPaint = new SKPaint
        {
            Color = DnfMarkerColor.WithAlpha(alpha),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 4,
            IsAntialias = true,
            StrokeCap = SKStrokeCap.Round
        };

        canvas.DrawLine(-12, -12, 12, 12, markerPaint);
        canvas.DrawLine(-12, 12, 12, -12, markerPaint);

        canvas.Restore();

        // Bib number below the X (not rotated)
        canvas.Save();
        canvas.Translate(position.X, position.Y + 20 * scale);
        canvas.Scale(scale);

        using var bgPaint = new SKPaint { Color = SKColors.White.WithAlpha(alpha), Style = SKPaintStyle.Fill };
        using var textPaint = new SKPaint
        {
            Color = DnfMarkerColor.WithAlpha(alpha),
            TextSize = 10,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Inter", SKFontStyle.Bold),
            TextAlign = SKTextAlign.Center
        };

        var text = bib < 0 ? $"F{-bib}" : bib.ToString();
        var textWidth = textPaint.MeasureText(text);
        canvas.DrawRoundRect(new SKRoundRect(new SKRect(-textWidth / 2 - 3, -8, textWidth / 2 + 3, 4), 2), bgPaint);
        canvas.DrawText(text, 0, 0, textPaint);

        canvas.Restore();
    }

    private static void DrawSkis(SKCanvas canvas, byte alpha, float leanAngle)
    {
        using var skiPaint = new SKPaint { Color = SkiColor.WithAlpha(alpha), Style = SKPaintStyle.Fill, IsAntialias = true };

        // Skis edge MORE than body lean (angulation)
        // In real skiing, skiers bend at waist/knees to keep body more upright
        // while skis are aggressively edged into the snow
        // Negative value means rotate FURTHER in lean direction
        var skiAngle = -leanAngle * 0.4f;

        canvas.Save();
        canvas.RotateDegrees(-skiAngle);

        // Left ski
        canvas.DrawRoundRect(new SKRoundRect(new SKRect(-12, 18, -4, 38), 2), skiPaint);

        // Right ski
        canvas.DrawRoundRect(new SKRoundRect(new SKRect(4, 18, 12, 38), 2), skiPaint);

        canvas.Restore();
    }

    private static void DrawLegs(SKCanvas canvas, SKColor suitColor)
    {
        using var legPaint = new SKPaint { Color = suitColor, Style = SKPaintStyle.Fill, IsAntialias = true };

        // Athletic stance - legs spread
        // Left leg
        canvas.DrawRoundRect(new SKRoundRect(new SKRect(-10, 5, -3, 20), 2), legPaint);

        // Right leg
        canvas.DrawRoundRect(new SKRoundRect(new SKRect(3, 5, 10, 20), 2), legPaint);
    }

    private static void DrawTorso(SKCanvas canvas, SKColor suitColor)
    {
        using var torsoPaint = new SKPaint { Color = suitColor, Style = SKPaintStyle.Fill, IsAntialias = true };

        // Trapezoid torso (wider shoulders)
        using var path = new SKPath();
        path.MoveTo(-10, -15);  // Left shoulder
        path.LineTo(10, -15);   // Right shoulder
        path.LineTo(7, 8);      // Right hip
        path.LineTo(-7, 8);     // Left hip
        path.Close();

        canvas.DrawPath(path, torsoPaint);
    }

    private static void DrawArmsAndPoles(SKCanvas canvas, SKColor suitColor, byte alpha)
    {
        using var armPaint = new SKPaint { Color = suitColor, Style = SKPaintStyle.Fill, IsAntialias = true };
        using var polePaint = new SKPaint { Color = PoleColor.WithAlpha(alpha), Style = SKPaintStyle.Stroke, StrokeWidth = 2, IsAntialias = true };

        // Left arm (angled forward)
        canvas.Save();
        canvas.Translate(-10, -12);
        canvas.RotateDegrees(-30);
        canvas.DrawRoundRect(new SKRoundRect(new SKRect(-2, 0, 2, 15), 2), armPaint);
        // Pole
        canvas.DrawLine(0, 12, 0, 40, polePaint);
        canvas.Restore();

        // Right arm
        canvas.Save();
        canvas.Translate(10, -12);
        canvas.RotateDegrees(30);
        canvas.DrawRoundRect(new SKRoundRect(new SKRect(-2, 0, 2, 15), 2), armPaint);
        // Pole
        canvas.DrawLine(0, 12, 0, 40, polePaint);
        canvas.Restore();
    }

    private static void DrawHead(SKCanvas canvas, byte alpha)
    {
        // Helmet
        using var helmetPaint = new SKPaint { Color = HelmetColor.WithAlpha(alpha), Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawOval(new SKRect(-6, -26, 6, -16), helmetPaint);

        // Goggles
        using var gogglePaint = new SKPaint { Color = GogglesColor.WithAlpha(alpha), Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawRoundRect(new SKRoundRect(new SKRect(-5, -23, 5, -18), 2), gogglePaint);
    }

    private static void DrawBibNumber(SKCanvas canvas, int bib, byte alpha, float yOffset = 0)
    {
        // White background for bib
        using var bgPaint = new SKPaint { Color = SKColors.White.WithAlpha(alpha), Style = SKPaintStyle.Fill };
        using var textPaint = new SKPaint
        {
            Color = SKColors.Black.WithAlpha(alpha),
            TextSize = 8,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Inter", SKFontStyle.Bold),
            TextAlign = SKTextAlign.Center
        };

        var text = bib < 0 ? $"F{-bib}" : bib.ToString();
        var textWidth = textPaint.MeasureText(text);

        var bibY = -8 + yOffset;
        canvas.DrawRoundRect(new SKRoundRect(new SKRect(-textWidth / 2 - 2, bibY - 6, textWidth / 2 + 2, bibY + 2), 2), bgPaint);
        canvas.DrawText(text, 0, bibY, textPaint);
    }
}
