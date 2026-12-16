namespace Simmer.Core.Simulation;

public enum SkierStatus
{
    NotStarted,
    InGate,
    OnCourse,
    Finished,
    DNF,
    DNS
}

public class SkierState
{
    public Bib Bib { get; set; }
    public string? Name { get; set; }
    public int StartPosition { get; set; }
    public SkierStatus Status { get; set; } = SkierStatus.NotStarted;
    public DateTime? StartTime { get; set; }
    public DateTime? FinishTime { get; set; }
    public TimeSpan? ElapsedTime => FinishTime.HasValue && StartTime.HasValue
        ? FinishTime.Value - StartTime.Value
        : null;

    /// <summary>
    /// The planned run time for this racer (used for visualization synchronization).
    /// Set before the racer starts so the visual progress matches TTS timing.
    /// </summary>
    public TimeSpan? PlannedRunTime { get; set; }

    /// <summary>
    /// Time of day when the start pulse was sent.
    /// Used for hand time requests.
    /// </summary>
    public TimeSpan? StartTimeOfDay { get; set; }

    /// <summary>
    /// Time of day when the finish beep sounded.
    /// Used for hand time requests.
    /// </summary>
    public TimeSpan? FinishTimeOfDay { get; set; }
}
