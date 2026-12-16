using System;
using System.Collections.Generic;

namespace Simmer.UI.Wpf.Visualization;

/// <summary>
/// Visual status of a racer for rendering purposes.
/// </summary>
public enum RacerVizStatus
{
    NotStarted,
    InGate,
    OnCourse,
    Finished,
    Dnf,
    Dns
}

/// <summary>
/// Visual representation of a single racer for rendering.
/// </summary>
public sealed record RacerViz(
    int Bib,
    RacerVizStatus Status,
    double Progress,
    double LaneOffset,
    double Opacity,
    TimeSpan? AnimationAge,
    double LeanAngle = 0
);

/// <summary>
/// Visual representation of a bear crossing the course.
/// </summary>
public sealed record BearCrossingViz(
    double Progress,
    double LateralPosition,
    TimeSpan Age,
    TimeSpan Duration
);

/// <summary>
/// Type of gate used in the race.
/// </summary>
public enum GateType
{
    SinglePole,
    Panel
}

/// <summary>
/// Pattern type for a gate.
/// </summary>
public enum GatePattern
{
    Standard,
    Hairpin,
    Flush,
    Delay
}

/// <summary>
/// Visual representation of a single gate on the course.
/// </summary>
public sealed record GateViz(
    int Number,
    double Progress,
    double LateralOffset,
    bool IsRed,
    GateType Type,
    GatePattern Pattern = GatePattern.Standard
);

/// <summary>
/// Complete course layout including all gates.
/// </summary>
public sealed record CourseLayoutViz(
    IReadOnlyList<GateViz> Gates,
    string Discipline
);

/// <summary>
/// A complete frame of visualization state.
/// </summary>
public sealed class RaceVizFrame
{
    public TimeSpan SimTime { get; init; }
    public IReadOnlyList<RacerViz> Racers { get; init; } = Array.Empty<RacerViz>();
    public BearCrossingViz? BearCrossing { get; init; }
    public int? BibInGate { get; init; }
    public IReadOnlyList<int> BibsOnCourse { get; init; } = Array.Empty<int>();
    public int? LastFinishedBib { get; init; }
    public int? CountdownSeconds { get; init; }
    public bool IsPaused { get; init; }
    public bool IsRaceComplete { get; init; }
    public CourseLayoutViz? CourseLayout { get; init; }
}
