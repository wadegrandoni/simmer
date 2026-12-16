using System;
using System.Collections.Generic;
using SkiaSharp;

namespace Simmer.UI.Wpf.Visualization;

/// <summary>
/// Mathematical functions for course layout and racer positioning.
/// Uses SkiaSharp types for WPF+SkiaSharp rendering.
/// </summary>
public static class CourseMath
{
    public const int MaxLanes = 4;
    private const double LaneWidthFraction = 0.07;
    private const double SCurveAmplitude = 0.15;
    private const double MinPerspectiveScale = 0.25;
    private const double MaxPerspectiveScale = 1.4;

    public static SKPoint CoursePoint(double progress, SKSize size, double laneOffset = 0)
    {
        progress = Math.Clamp(progress, 0, 1);
        laneOffset = Math.Clamp(laneOffset, -1, 1);

        var y = (float)(size.Height * progress);
        var centerX = size.Width * 0.5 + Math.Sin(progress * Math.PI * 2) * (size.Width * SCurveAmplitude);
        var x = (float)(centerX + laneOffset * (size.Width * LaneWidthFraction));

        return new SKPoint(x, y);
    }

    public static double GetLaneOffset(int laneIndex)
    {
        return laneIndex switch
        {
            0 => -0.75,
            1 => -0.25,
            2 => 0.25,
            3 => 0.75,
            _ => 0
        };
    }

    public static double CalculateProgress(TimeSpan elapsedSinceStart, TimeSpan expectedRunTime)
    {
        if (expectedRunTime <= TimeSpan.Zero) return 0;
        var progress = elapsedSinceStart.TotalSeconds / expectedRunTime.TotalSeconds;
        return Math.Clamp(progress, 0, 1);
    }

    public static double CalculateFadeOpacity(TimeSpan timeSinceFinish, TimeSpan fadeDuration)
    {
        if (fadeDuration <= TimeSpan.Zero) return 0;
        var fadeProgress = timeSinceFinish.TotalSeconds / fadeDuration.TotalSeconds;
        return Math.Clamp(1.0 - fadeProgress, 0, 1);
    }

    public static double CalculateTumbleRotation(TimeSpan animationAge, TimeSpan tumbleDuration)
    {
        if (tumbleDuration <= TimeSpan.Zero || animationAge >= tumbleDuration)
            return 360;

        var progress = animationAge.TotalSeconds / tumbleDuration.TotalSeconds;
        var easedProgress = 1 - Math.Pow(1 - progress, 2);
        return easedProgress * 360;
    }

    public static double CalculateBearCrossingPosition(TimeSpan animationAge, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero) return 1;
        var progress = Math.Clamp(animationAge.TotalSeconds / duration.TotalSeconds, 0, 1);
        return -1 + (progress * 2);
    }

    public static bool IsBearCrossingComplete(TimeSpan animationAge, TimeSpan duration)
    {
        return animationAge >= duration;
    }

    public static double GetPerspectiveScale(double progress)
    {
        progress = Math.Clamp(progress, 0, 1);
        var t = progress * progress;
        return MinPerspectiveScale + t * (MaxPerspectiveScale - MinPerspectiveScale);
    }

    public static SKPoint CoursePointPerspective(double progress, SKSize size, double lateralOffset)
    {
        progress = Math.Clamp(progress, 0, 1);
        lateralOffset = Math.Clamp(lateralOffset, -0.15, 0.15);

        var yProgress = progress * progress;
        var y = (float)(size.Height * (0.08 + yProgress * 0.87));

        var centerX = size.Width * 0.5;
        var perspectiveScale = 2.0 + progress * 4.0;
        var x = (float)(centerX + lateralOffset * size.Width * perspectiveScale);

        return new SKPoint(x, y);
    }

    public static SKPoint GatePosition(GateViz gate, SKSize size)
    {
        return CoursePointPerspective(gate.Progress, size, gate.LateralOffset);
    }

    public static SKPoint RacerPositionPerspective(double progress, SKSize size, IReadOnlyList<GateViz> gates, double laneOffset = 0)
    {
        var racingLineOffset = CourseLayoutGenerator.GetRacingLineOffset(progress, gates);
        var totalOffset = racingLineOffset + laneOffset * 0.005;
        return CoursePointPerspective(progress, size, totalOffset);
    }
}
