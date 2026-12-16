namespace Simmer.Core.Parrot.Types;

/// <summary>
/// State of a parrot window in its lifecycle.
/// </summary>
public enum ParrotWindowState
{
    /// <summary>
    /// Queued, waiting for previous window to complete.
    /// </summary>
    Pending,

    /// <summary>
    /// Currently capturing audio.
    /// </summary>
    Active,

    /// <summary>
    /// Audio captured, awaiting transcription.
    /// </summary>
    Closed,

    /// <summary>
    /// Transcribed and scored.
    /// </summary>
    Completed
}

/// <summary>
/// Represents a time window during which operator response is expected.
/// </summary>
public class ParrotWindow
{
    /// <summary>
    /// Unique identifier for this window.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// The expected operator call.
    /// </summary>
    public required ExpectedCall ExpectedCall { get; init; }

    /// <summary>
    /// Duration of the prompt that triggered this window.
    /// </summary>
    public required TimeSpan PromptDuration { get; init; }

    /// <summary>
    /// Current state of the window.
    /// </summary>
    public ParrotWindowState State { get; set; } = ParrotWindowState.Pending;

    /// <summary>
    /// When the window was created (pending state).
    /// </summary>
    public DateTime CreatedTime { get; init; } = DateTime.UtcNow;

    /// <summary>
    /// When the window became active (started capturing).
    /// </summary>
    public DateTime? StartTime { get; set; }

    /// <summary>
    /// When the window closed (stopped capturing).
    /// </summary>
    public DateTime? EndTime { get; set; }

    /// <summary>
    /// When voice was first detected in this window (VAD timing).
    /// </summary>
    public DateTime? FirstVoiceTime { get; set; }

    /// <summary>
    /// When transcription started for this window.
    /// </summary>
    public DateTime? TranscriptionStartTime { get; set; }

    /// <summary>
    /// When transcription completed for this window.
    /// </summary>
    public DateTime? TranscriptionEndTime { get; set; }

    /// <summary>
    /// Fixed window duration for listening to operator response.
    /// Set by the window manager based on configuration.
    /// </summary>
    public required TimeSpan WindowDuration { get; init; }

    /// <summary>
    /// Captured audio data (PCM int16 mono 16kHz) extracted from ring buffer.
    /// </summary>
    public short[]? CapturedAudio { get; set; }

    /// <summary>
    /// Result of transcription and scoring.
    /// </summary>
    public ParrotScore? Score { get; set; }

    /// <summary>
    /// Whether PTT was held during the capture window.
    /// For PTT-driven windows, this is always true.
    /// For time-based windows, this captures the PTT state at window close.
    /// </summary>
    public bool PttHeldDuringWindow { get; set; }
}
