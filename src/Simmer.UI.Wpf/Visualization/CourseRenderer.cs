using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;

namespace Simmer.UI.Wpf.Visualization;

/// <summary>
/// Handles all drawing operations for the course visualization using SkiaSharp.
/// Renders from perspective of finish area looking up the hill.
/// </summary>
public static class CourseRenderer
{
    // Colors
    private static readonly SKColor SnowColor = new(248, 252, 255);
    private static readonly SKColor SnowShadowColor = new(220, 235, 250);
    private static readonly SKColor StartBannerColor = new(76, 175, 80);
    private static readonly SKColor FinishBannerColor = new(244, 67, 54);
    private static readonly SKColor GateRedColor = new(220, 40, 40);
    private static readonly SKColor GateBlueColor = new(30, 100, 200);
    private static readonly SKColor TextColor = new(33, 33, 33);
    private static readonly SKColor RacerHighlightColor = new(255, 193, 7);

    /// <summary>
    /// Renders the complete frame to the SkiaSharp canvas.
    /// </summary>
    public static void Draw(SKCanvas canvas, SKSize size, RaceVizFrame frame)
    {
        if (size.Width <= 0 || size.Height <= 0)
            return;

        var gates = frame.CourseLayout?.Gates ?? Array.Empty<GateViz>();

        DrawBackground(canvas, size);
        DrawGates(canvas, size, gates);
        DrawStartArea(canvas, size, frame);
        DrawFinishBanner(canvas, size, frame);

        var sortedRacers = frame.Racers
            .Where(r => r.Status != RacerVizStatus.Dns && r.Status != RacerVizStatus.NotStarted)
            .OrderBy(r => r.Progress)
            .ToList();

        foreach (var racer in sortedRacers)
        {
            DrawRacer(canvas, size, racer, gates, frame.BibsOnCourse.Contains(racer.Bib));
        }

        if (frame.IsPaused)
        {
            DrawPausedOverlay(canvas, size);
        }
    }

    private static void DrawBackground(SKCanvas canvas, SKSize size)
    {
        using var shader = SKShader.CreateLinearGradient(
            new SKPoint(size.Width / 2, 0),
            new SKPoint(size.Width / 2, size.Height),
            new[] { SnowColor, SnowShadowColor },
            null,
            SKShaderTileMode.Clamp);

        using var paint = new SKPaint { Shader = shader };
        canvas.DrawRect(0, 0, size.Width, size.Height, paint);
    }

    private static void DrawGates(SKCanvas canvas, SKSize size, IReadOnlyList<GateViz> gates)
    {
        foreach (var gate in gates.OrderBy(g => g.Progress))
        {
            var scale = (float)CourseMath.GetPerspectiveScale(gate.Progress);
            var position = CourseMath.GatePosition(gate, size);

            if (gate.Type == GateType.SinglePole)
            {
                DrawSlalomPole(canvas, position, gate, scale);
            }
            else
            {
                DrawPanelGate(canvas, position, gate, scale);
            }
        }
    }

    private static void DrawSlalomPole(SKCanvas canvas, SKPoint position, GateViz gate, float scale)
    {
        var color = gate.IsRed ? GateRedColor : GateBlueColor;

        var poleHeight = 25 * scale;
        var poleWidth = 4 * scale;

        using var polePaint = new SKPaint
        {
            Color = color,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };

        var poleRect = new SKRoundRect(
            new SKRect(
                position.X - poleWidth / 2,
                position.Y - poleHeight,
                position.X + poleWidth / 2,
                position.Y),
            poleWidth / 2);

        canvas.DrawRoundRect(poleRect, polePaint);

        // Gate number
        if (scale > 0.4f)
        {
            var fontSize = Math.Max(6, 8 * scale);
            using var textPaint = new SKPaint
            {
                Color = color.WithAlpha(180),
                TextSize = fontSize,
                IsAntialias = true,
                Typeface = SKTypeface.FromFamilyName("Inter", SKFontStyle.Normal)
            };

            canvas.DrawText(gate.Number.ToString(), position.X + poleWidth, position.Y - poleHeight / 2, textPaint);
        }
    }

    private static void DrawPanelGate(SKCanvas canvas, SKPoint position, GateViz gate, float scale)
    {
        var color = gate.IsRed ? GateRedColor : GateBlueColor;

        var poleHeight = 35 * scale;
        var poleWidth = 3 * scale;
        var panelWidth = 32 * scale;
        var panelHeight = 22 * scale;
        var poleSpacing = panelWidth + poleWidth * 2;

        using var polePaint = new SKPaint { Color = color, Style = SKPaintStyle.Fill, IsAntialias = true };
        using var panelPaint = new SKPaint { Color = color.WithAlpha(217), Style = SKPaintStyle.Fill, IsAntialias = true };

        // Left pole
        var leftPoleX = position.X - poleSpacing / 2;
        canvas.DrawRoundRect(
            new SKRoundRect(
                new SKRect(leftPoleX - poleWidth / 2, position.Y - poleHeight, leftPoleX + poleWidth / 2, position.Y),
                poleWidth / 2),
            polePaint);

        // Right pole
        var rightPoleX = position.X + poleSpacing / 2;
        canvas.DrawRoundRect(
            new SKRoundRect(
                new SKRect(rightPoleX - poleWidth / 2, position.Y - poleHeight, rightPoleX + poleWidth / 2, position.Y),
                poleWidth / 2),
            polePaint);

        // Panel
        var panelTop = position.Y - poleHeight + 3 * scale;
        canvas.DrawRoundRect(
            new SKRoundRect(
                new SKRect(position.X - panelWidth / 2, panelTop, position.X + panelWidth / 2, panelTop + panelHeight),
                2),
            panelPaint);

        // Gate number on panel
        if (scale > 0.35f)
        {
            var fontSize = Math.Max(7, 10 * scale);
            using var textPaint = new SKPaint
            {
                Color = SKColors.White,
                TextSize = fontSize,
                IsAntialias = true,
                Typeface = SKTypeface.FromFamilyName("Inter", SKFontStyle.Bold),
                TextAlign = SKTextAlign.Center
            };

            canvas.DrawText(gate.Number.ToString(), position.X, panelTop + (panelHeight + fontSize) / 2, textPaint);
        }
    }

    private static void DrawStartArea(SKCanvas canvas, SKSize size, RaceVizFrame frame)
    {
        var startY = size.Height * 0.03f;
        var startWidth = size.Width * 0.25f;
        var startHeight = 12f;
        var centerX = size.Width / 2;

        using var bannerPaint = new SKPaint { Color = StartBannerColor, Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawRoundRect(
            new SKRoundRect(new SKRect(centerX - startWidth / 2, startY, centerX + startWidth / 2, startY + startHeight), 3),
            bannerPaint);

        using var textPaint = new SKPaint
        {
            Color = SKColors.White,
            TextSize = 8,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Inter", SKFontStyle.Bold),
            TextAlign = SKTextAlign.Center
        };

        canvas.DrawText("START", centerX, startY + startHeight / 2 + 3, textPaint);

        // Countdown
        if (frame.CountdownSeconds.HasValue)
        {
            using var countdownPaint = new SKPaint
            {
                Color = RacerHighlightColor,
                TextSize = 14,
                IsAntialias = true,
                Typeface = SKTypeface.FromFamilyName("Inter", SKFontStyle.Bold),
                TextAlign = SKTextAlign.Center
            };

            canvas.DrawText(frame.CountdownSeconds.Value.ToString(), centerX, startY + startHeight + 15, countdownPaint);
        }
    }

    private static void DrawFinishBanner(SKCanvas canvas, SKSize size, RaceVizFrame frame)
    {
        var finishY = size.Height * 0.92f;
        var finishWidth = size.Width * 0.7f;
        var finishHeight = 28f;
        var centerX = size.Width / 2;

        using var bannerPaint = new SKPaint { Color = FinishBannerColor, Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawRoundRect(
            new SKRoundRect(new SKRect(centerX - finishWidth / 2, finishY, centerX + finishWidth / 2, finishY + finishHeight), 4),
            bannerPaint);

        using var textPaint = new SKPaint
        {
            Color = SKColors.White,
            TextSize = 16,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Inter", SKFontStyle.Bold),
            TextAlign = SKTextAlign.Center
        };

        canvas.DrawText("FINISH", centerX, finishY + finishHeight / 2 + 5, textPaint);

        // Last finished bib
        if (frame.LastFinishedBib.HasValue)
        {
            using var lastPaint = new SKPaint
            {
                Color = TextColor,
                TextSize = 12,
                IsAntialias = true,
                Typeface = SKTypeface.FromFamilyName("Inter", SKFontStyle.Bold)
            };

            canvas.DrawText($"Last: #{frame.LastFinishedBib.Value}", centerX + finishWidth / 2 + 10, finishY + finishHeight / 2 + 4, lastPaint);
        }
    }

    private static void DrawRacer(SKCanvas canvas, SKSize size, RacerViz racer, IReadOnlyList<GateViz> gates, bool isHighlighted)
    {
        if (racer.Status == RacerVizStatus.Finished && racer.Opacity < 0.05)
            return;

        if (racer.Status == RacerVizStatus.InGate)
        {
            DrawRacerInGate(canvas, size, racer);
            return;
        }

        var scale = (float)CourseMath.GetPerspectiveScale(racer.Progress);
        var position = CourseMath.RacerPositionPerspective(racer.Progress, size, gates, racer.LaneOffset);

        if (racer.Status == RacerVizStatus.Dnf)
        {
            var rotation = 0.0;
            if (racer.AnimationAge.HasValue)
            {
                rotation = CourseMath.CalculateTumbleRotation(racer.AnimationAge.Value, TimeSpan.FromSeconds(0.7));
            }
            SkierRenderer.DrawDnf(canvas, position, scale, rotation, racer.Bib, racer.Opacity);
            return;
        }

        SkierRenderer.Draw(canvas, position, scale, racer.LeanAngle, racer.Bib, racer.Opacity, isHighlighted);
    }

    private static void DrawRacerInGate(SKCanvas canvas, SKSize size, RacerViz racer)
    {
        var startY = size.Height * 0.06f;
        var position = new SKPoint(size.Width / 2, startY);
        var scale = (float)CourseMath.GetPerspectiveScale(0.02);

        SkierRenderer.DrawInGate(canvas, position, scale, racer.Bib, 1.0);
    }

    private static void DrawPausedOverlay(SKCanvas canvas, SKSize size)
    {
        using var overlayPaint = new SKPaint { Color = SKColors.Black.WithAlpha(77) };
        canvas.DrawRect(0, 0, size.Width, size.Height, overlayPaint);

        using var textPaint = new SKPaint
        {
            Color = SKColors.White,
            TextSize = 36,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Inter", SKFontStyle.Bold),
            TextAlign = SKTextAlign.Center
        };

        canvas.DrawText("PAUSED", size.Width / 2, size.Height / 2 + 12, textPaint);
    }
}
