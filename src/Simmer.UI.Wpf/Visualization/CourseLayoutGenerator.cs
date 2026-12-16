using System;
using System.Collections.Generic;

namespace Simmer.UI.Wpf.Visualization;

/// <summary>
/// Generates course layouts with gates based on race discipline.
/// </summary>
public static class CourseLayoutGenerator
{
    public static CourseLayoutViz Generate(string discipline)
    {
        var parameters = GetDisciplineParameters(discipline);
        var gates = GeneratePatternedCourse(parameters);
        return new CourseLayoutViz(gates, discipline);
    }

    private sealed record DisciplineParams(
        int GateCount,
        GateType Type,
        double MaxOffsetRatio,
        int MinHairpins,
        int MaxHairpins,
        int MinFlushes,
        int MaxFlushes,
        int MinDelays,
        int MaxDelays
    );

    private static DisciplineParams GetDisciplineParameters(string discipline)
    {
        return discipline.ToUpperInvariant() switch
        {
            "SL" => new DisciplineParams(32, GateType.SinglePole, 0.45, 3, 6, 1, 3, 1, 3),
            "GS" => new DisciplineParams(20, GateType.Panel, 0.40, 0, 0, 0, 0, 1, 3),
            "SG" => new DisciplineParams(12, GateType.Panel, 0.35, 0, 0, 0, 0, 0, 2),
            "DH" => new DisciplineParams(8, GateType.Panel, 0.30, 0, 0, 0, 0, 0, 1),
            _ => new DisciplineParams(20, GateType.Panel, 0.40, 0, 0, 0, 0, 1, 3)
        };
    }

    private static IReadOnlyList<GateViz> GeneratePatternedCourse(DisciplineParams param)
    {
        var random = new Random(42);
        var startProgress = 0.05;
        var endProgress = 0.98;
        var totalCourseLength = endProgress - startProgress;

        var numHairpins = random.Next(param.MinHairpins, param.MaxHairpins + 1);
        var numFlushes = random.Next(param.MinFlushes, param.MaxFlushes + 1);
        var numDelays = random.Next(param.MinDelays, param.MaxDelays + 1);

        var template = GenerateCourseTemplate(param.GateCount, numHairpins, numFlushes, numDelays, random);

        var spacingWeights = new double[param.GateCount];
        for (int i = 0; i < template.Count; i++)
        {
            spacingWeights[i] = template[i] switch
            {
                GatePattern.Hairpin => 0.55,
                GatePattern.Flush => 0.35,
                GatePattern.Delay => 1.8,
                _ => 1.0
            };
        }

        var totalWeight = 0.0;
        for (int i = 1; i < spacingWeights.Length; i++)
        {
            totalWeight += spacingWeights[i];
        }

        var spacingScale = totalCourseLength / totalWeight;
        var baseSpacing = totalCourseLength / (param.GateCount - 1);
        var maxOffset = baseSpacing * param.MaxOffsetRatio;

        var gates = new List<GateViz>(param.GateCount);
        var progress = startProgress;
        var currentSide = -1.0;
        var courseDrift = 0.0;
        var driftDirection = 1.0;
        var flushEntrySide = 0.0;

        for (int i = 0; i < template.Count; i++)
        {
            var pattern = template[i];

            if (i > 0)
            {
                progress += spacingWeights[i] * spacingScale;
            }

            if (pattern == GatePattern.Standard && i % 6 == 0 && i > 0)
            {
                if (random.NextDouble() < 0.3)
                {
                    driftDirection = -driftDirection;
                }
                courseDrift += driftDirection * maxOffset * 0.1;
                courseDrift = Math.Clamp(courseDrift, -maxOffset * 2, maxOffset * 2);
            }

            double gateOffset;
            switch (pattern)
            {
                case GatePattern.Flush:
                    if (i == 0 || template[i - 1] != GatePattern.Flush)
                    {
                        flushEntrySide = currentSide;
                    }
                    gateOffset = flushEntrySide * 0.02 + (random.NextDouble() - 0.5) * 0.01 + courseDrift;
                    break;

                case GatePattern.Delay:
                    var delayMagnitude = maxOffset * (0.8 + random.NextDouble() * 0.2);
                    gateOffset = currentSide * delayMagnitude + courseDrift;
                    break;

                case GatePattern.Hairpin:
                    currentSide = -currentSide;
                    var hairpinMagnitude = maxOffset * (0.6 + random.NextDouble() * 0.3);
                    gateOffset = currentSide * hairpinMagnitude + courseDrift;
                    break;

                default:
                    currentSide = -currentSide;
                    var offsetMagnitude = maxOffset * (0.7 + random.NextDouble() * 0.3);
                    gateOffset = currentSide * offsetMagnitude + courseDrift;
                    break;
            }

            gateOffset = Math.Clamp(gateOffset, -maxOffset * 2.5, maxOffset * 2.5);
            var isRed = i % 2 == 0;

            gates.Add(new GateViz(
                Number: i + 1,
                Progress: progress,
                LateralOffset: gateOffset,
                IsRed: isRed,
                Type: param.Type,
                Pattern: pattern
            ));
        }

        return gates;
    }

    private static List<GatePattern> GenerateCourseTemplate(
        int gateCount, int numHairpins, int numFlushes, int numDelays, Random random)
    {
        var template = new List<GatePattern>(gateCount);
        for (int i = 0; i < gateCount; i++)
        {
            template.Add(GatePattern.Standard);
        }

        var minGate = 3;
        var maxGate = gateCount - 4;

        if (maxGate <= minGate + 10)
        {
            return template;
        }

        var availablePositions = new List<int>();
        for (int i = minGate; i <= maxGate; i++)
        {
            availablePositions.Add(i);
        }

        for (int i = availablePositions.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (availablePositions[i], availablePositions[j]) = (availablePositions[j], availablePositions[i]);
        }

        var placedPatterns = new List<(int start, int end)>();

        bool PositionIsClear(int start, int length)
        {
            int end = start + length - 1;
            foreach (var (pStart, pEnd) in placedPatterns)
            {
                if (start <= pEnd + 3 && end >= pStart - 3)
                {
                    return false;
                }
            }
            return end < gateCount - 3;
        }

        for (int f = 0; f < numFlushes; f++)
        {
            var flushLength = random.Next(3, 5);
            foreach (var pos in availablePositions)
            {
                if (PositionIsClear(pos, flushLength))
                {
                    for (int i = 0; i < flushLength && pos + i < gateCount; i++)
                    {
                        template[pos + i] = GatePattern.Flush;
                    }
                    placedPatterns.Add((pos, pos + flushLength - 1));
                    break;
                }
            }
        }

        for (int i = availablePositions.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (availablePositions[i], availablePositions[j]) = (availablePositions[j], availablePositions[i]);
        }

        for (int h = 0; h < numHairpins; h++)
        {
            foreach (var pos in availablePositions)
            {
                if (PositionIsClear(pos, 2))
                {
                    template[pos] = GatePattern.Hairpin;
                    template[pos + 1] = GatePattern.Hairpin;
                    placedPatterns.Add((pos, pos + 1));
                    break;
                }
            }
        }

        for (int i = availablePositions.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (availablePositions[i], availablePositions[j]) = (availablePositions[j], availablePositions[i]);
        }

        for (int d = 0; d < numDelays; d++)
        {
            foreach (var pos in availablePositions)
            {
                if (PositionIsClear(pos, 1))
                {
                    template[pos] = GatePattern.Delay;
                    placedPatterns.Add((pos, pos));
                    break;
                }
            }
        }

        return template;
    }

    public static double GetRacingLineOffset(double progress, IReadOnlyList<GateViz> gates)
    {
        if (gates.Count == 0)
            return 0;

        var lookAhead = 0.018;
        var adjustedProgress = Math.Min(1.0, progress + lookAhead);

        GateViz? prevGate = null;
        GateViz? nextGate = null;

        for (int i = 0; i < gates.Count; i++)
        {
            if (gates[i].Progress <= adjustedProgress)
            {
                prevGate = gates[i];
            }
            else
            {
                nextGate = gates[i];
                break;
            }
        }

        if (prevGate == null && nextGate != null)
        {
            var t = adjustedProgress / nextGate.Progress;
            var baseOffset = t * nextGate.LateralOffset;
            var passSideOffset = GetPassSideOffset(null, nextGate, t);
            return baseOffset + passSideOffset;
        }

        if (nextGate == null && prevGate != null)
        {
            return prevGate.LateralOffset;
        }

        if (prevGate != null && nextGate != null)
        {
            var segmentProgress = (adjustedProgress - prevGate.Progress) / (nextGate.Progress - prevGate.Progress);

            var t = nextGate.Pattern switch
            {
                GatePattern.Flush => segmentProgress,
                GatePattern.Hairpin => SharpStep(segmentProgress),
                _ => SmoothStep(segmentProgress)
            };

            var baseOffset = Lerp(prevGate.LateralOffset, nextGate.LateralOffset, t);
            var passSideOffset = GetPassSideOffset(prevGate, nextGate, segmentProgress);
            return baseOffset + passSideOffset;
        }

        return 0;
    }

    private static double GetPassSideOffset(GateViz? prevGate, GateViz targetGate, double approachProgress)
    {
        // Tighter arc to get closer to the inside of each gate
        const double baseOffset = 0.012;

        var offsetMultiplier = targetGate.Pattern switch
        {
            GatePattern.Flush => 0.3,     // Very tight for flush gates
            GatePattern.Hairpin => 0.8,   // Tighter arcs for hairpin gates
            GatePattern.Delay => 0.6,     // Moderate arc for delay gates
            _ => 0.7
        };

        var maxPassOffset = baseOffset * offsetMultiplier;

        // Direction: arc to the same side as the gate (outside the turn)
        // Gate on left (negative) -> arc left to approach from outside
        // Gate on right (positive) -> arc right to approach from outside
        double direction;
        if (Math.Abs(targetGate.LateralOffset) < 0.03)
        {
            // Gate near fall line (Flush) - use prev gate to determine approach
            if (prevGate != null)
                direction = prevGate.LateralOffset < 0 ? 1.0 : -1.0; // Approach from opposite side
            else
                direction = 1.0; // Default right approach
        }
        else
        {
            // Arc to the same side as the gate
            direction = targetGate.LateralOffset < 0 ? -1.0 : 1.0;
        }

        double bellCurve = Math.Sin(approachProgress * Math.PI);

        return direction * maxPassOffset * bellCurve;
    }

    public static double GetLeanAngle(double progress, IReadOnlyList<GateViz> gates)
    {
        if (gates.Count < 2)
            return 0;

        // Find current segment (between which two gates)
        GateViz? prevGate = null;
        GateViz? nextGate = null;

        for (int i = 0; i < gates.Count; i++)
        {
            if (gates[i].Progress <= progress)
            {
                prevGate = gates[i];
            }
            else
            {
                nextGate = gates[i];
                break;
            }
        }

        // Before first gate or after last gate
        if (nextGate == null)
            return 0;

        // Determine max lean based on next gate pattern
        var maxLean = nextGate.Pattern switch
        {
            GatePattern.Flush => 8.0,      // Less lean through flushes
            GatePattern.Hairpin => 25.0,   // Aggressive lean for hairpins
            GatePattern.Delay => 18.0,     // Sustained moderate lean
            _ => 20.0                       // Standard lean
        };

        // Calculate phase within segment (0 = at prevGate, 1 = at nextGate)
        double segmentProgress;
        if (prevGate != null)
        {
            var segmentLength = nextGate.Progress - prevGate.Progress;
            segmentProgress = segmentLength > 0
                ? (progress - prevGate.Progress) / segmentLength
                : 0;
        }
        else
        {
            // Before first gate
            segmentProgress = nextGate.Progress > 0
                ? progress / nextGate.Progress
                : 0;
        }

        // Add look-ahead so lean peaks just before reaching the gate (around 85% through segment)
        var adjustedProgress = Math.Min(1.0, segmentProgress + 0.15);

        // Sinusoidal lean: peaks at adjustedProgress = 0.5 (which is ~35% real progress)
        // and again near adjustedProgress = 1.0 (which is ~85% real progress)
        // We want max lean as approaching the gate, so use sin that peaks near end
        var leanPhase = Math.Sin(adjustedProgress * Math.PI);

        // Direction: lean INTO the turn (opposite to the gate's lateral offset)
        // Gate on right (positive offset) -> lean left (negative angle)
        // Gate on left (negative offset) -> lean right (positive angle)
        var leanDirection = nextGate.LateralOffset > 0 ? -1.0 : 1.0;

        return leanDirection * leanPhase * maxLean;
    }

    private static double Lerp(double a, double b, double t)
    {
        return a + (b - a) * t;
    }

    private static double SmoothStep(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static double SharpStep(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * t * (t * (t * 6 - 15) + 10);
    }
}
