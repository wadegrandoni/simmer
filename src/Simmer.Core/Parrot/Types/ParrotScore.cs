namespace Simmer.Core.Parrot.Types;

/// <summary>
/// Detailed breakdown of scoring components for debugging/display.
/// </summary>
public record ScoreBreakdown
{
    // For start calls
    public bool OnKeywordFound { get; init; }
    public bool InKeywordFound { get; init; }
    public int? DetectedOnBib { get; init; }
    public int? DetectedInBib { get; init; }
    public bool BibOrderCorrect { get; init; }

    // For sight/finish calls
    public bool SightKeywordFound { get; init; }
    public bool FinishKeywordFound { get; init; }
    public int? DetectedBib { get; init; }

    // Numbers detected in transcript
    public IReadOnlyList<int> DetectedNumbers { get; init; } = [];
}

/// <summary>
/// Result of scoring a transcription against expected call.
/// </summary>
public readonly record struct ParrotScore
{
    /// <summary>
    /// Whether the operator's response passed.
    /// </summary>
    public required bool Passed { get; init; }

    /// <summary>
    /// Whether this score was skipped (not counted in pass/fail stats).
    /// </summary>
    public bool Skipped { get; init; }

    /// <summary>
    /// Short reason explaining pass/fail.
    /// </summary>
    public required string Reason { get; init; }

    /// <summary>
    /// The type of call that was scored.
    /// </summary>
    public required ParrotType CallType { get; init; }

    /// <summary>
    /// The original transcription text.
    /// </summary>
    public required string TranscribedText { get; init; }

    /// <summary>
    /// The normalized text used for scoring.
    /// </summary>
    public required string NormalizedText { get; init; }

    /// <summary>
    /// Expected call details for reference.
    /// </summary>
    public required ExpectedCall ExpectedCall { get; init; }

    /// <summary>
    /// Time taken for transcription.
    /// </summary>
    public required TimeSpan TranscriptionTime { get; init; }

    /// <summary>
    /// Duration of the capture window.
    /// </summary>
    public required TimeSpan WindowDuration { get; init; }

    /// <summary>
    /// Detailed breakdown of scoring components (for debugging/display).
    /// </summary>
    public ScoreBreakdown? Breakdown { get; init; }

    /// <summary>
    /// Timestamp when this score was generated.
    /// </summary>
    public DateTime Timestamp { get; init; }
}
