using System;

namespace Simmer.UI.Wpf.Visualization;

/// <summary>
/// Tracks the timeline and state of a single racer for visualization purposes.
/// Updated from simulation events and used to compute per-frame visual state.
/// </summary>
internal sealed class RacerTimeline
{
    /// <summary>
    /// The racer's bib number.
    /// </summary>
    public int Bib { get; }

    /// <summary>
    /// Current visualization status.
    /// </summary>
    public RacerVizStatus Status { get; set; } = RacerVizStatus.NotStarted;

    /// <summary>
    /// Simulation time when the racer entered the gate.
    /// </summary>
    public TimeSpan? InGateSimTime { get; set; }

    /// <summary>
    /// Simulation time when the racer started (left the gate).
    /// </summary>
    public TimeSpan? StartSimTime { get; set; }

    /// <summary>
    /// Simulation time when the racer finished.
    /// </summary>
    public TimeSpan? FinishSimTime { get; set; }

    /// <summary>
    /// Simulation time when a DNF occurred.
    /// </summary>
    public TimeSpan? DnfSimTime { get; set; }

    /// <summary>
    /// Expected run time for progress interpolation.
    /// </summary>
    public TimeSpan ExpectedRunTime { get; set; } = TimeSpan.FromSeconds(90);

    /// <summary>
    /// Progress at which a DNF occurred (frozen position).
    /// </summary>
    public double? CrashProgress { get; set; }

    /// <summary>
    /// Assigned lane index for visual separation (0-3).
    /// </summary>
    public int LaneIndex { get; set; }

    public RacerTimeline(int bib)
    {
        Bib = bib;
    }

    /// <summary>
    /// Computes the current progress for this racer given the simulation time.
    /// </summary>
    /// <param name="simNow">Current simulation time.</param>
    /// <returns>Progress value (0 to 1).</returns>
    public double GetProgress(TimeSpan simNow)
    {
        return Status switch
        {
            RacerVizStatus.NotStarted => 0,
            RacerVizStatus.InGate => 0,
            RacerVizStatus.OnCourse => CalculateOnCourseProgress(simNow),
            RacerVizStatus.Finished => 1.0,
            RacerVizStatus.Dnf => CrashProgress ?? 0.5,
            RacerVizStatus.Dns => 0,
            _ => 0
        };
    }

    /// <summary>
    /// Computes the opacity for this racer (for fade effects).
    /// </summary>
    /// <param name="simNow">Current simulation time.</param>
    /// <param name="fadeDuration">Duration of the fade-out effect for finished racers.</param>
    /// <param name="dnfFadeDuration">Duration of the fade-out effect for DNF markers.</param>
    /// <returns>Opacity value (0 to 1).</returns>
    public double GetOpacity(TimeSpan simNow, TimeSpan fadeDuration, TimeSpan dnfFadeDuration)
    {
        // Finished racers fade
        if (Status == RacerVizStatus.Finished && FinishSimTime.HasValue)
        {
            var timeSinceFinish = simNow - FinishSimTime.Value;
            return CourseMath.CalculateFadeOpacity(timeSinceFinish, fadeDuration);
        }

        // DNF markers fade
        if (Status == RacerVizStatus.Dnf && DnfSimTime.HasValue)
        {
            var timeSinceDnf = simNow - DnfSimTime.Value;
            return CourseMath.CalculateFadeOpacity(timeSinceDnf, dnfFadeDuration);
        }

        return 1.0;
    }

    /// <summary>
    /// Gets the animation age for effects (tumble, celebration).
    /// </summary>
    /// <param name="simNow">Current simulation time.</param>
    /// <returns>Time since the animation-triggering event.</returns>
    public TimeSpan? GetAnimationAge(TimeSpan simNow)
    {
        return Status switch
        {
            RacerVizStatus.Dnf when DnfSimTime.HasValue => simNow - DnfSimTime.Value,
            RacerVizStatus.Finished when FinishSimTime.HasValue => simNow - FinishSimTime.Value,
            _ => null
        };
    }

    /// <summary>
    /// Creates the RacerViz record for the current frame.
    /// </summary>
    /// <param name="simNow">Current simulation time.</param>
    /// <param name="fadeDuration">Duration of the fade-out effect for finished racers.</param>
    /// <param name="dnfFadeDuration">Duration of the fade-out effect for DNF markers.</param>
    /// <param name="gates">Course gates for lean angle calculation.</param>
    /// <returns>A RacerViz record for rendering.</returns>
    public RacerViz ToViz(TimeSpan simNow, TimeSpan fadeDuration, TimeSpan dnfFadeDuration, System.Collections.Generic.IReadOnlyList<GateViz>? gates = null)
    {
        var progress = GetProgress(simNow);
        var leanAngle = 0.0;

        // Calculate lean angle based on gates if available and racer is on course
        if (gates != null && gates.Count > 0 && Status == RacerVizStatus.OnCourse)
        {
            leanAngle = CourseLayoutGenerator.GetLeanAngle(progress, gates);
        }

        return new RacerViz(
            Bib: Bib,
            Status: Status,
            Progress: progress,
            LaneOffset: CourseMath.GetLaneOffset(LaneIndex),
            Opacity: GetOpacity(simNow, fadeDuration, dnfFadeDuration),
            AnimationAge: GetAnimationAge(simNow),
            LeanAngle: leanAngle
        );
    }

    private double CalculateOnCourseProgress(TimeSpan simNow)
    {
        if (!StartSimTime.HasValue)
            return 0;

        var elapsed = simNow - StartSimTime.Value;
        return CourseMath.CalculateProgress(elapsed, ExpectedRunTime);
    }
}
