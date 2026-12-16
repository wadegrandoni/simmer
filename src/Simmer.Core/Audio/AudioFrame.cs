namespace Simmer.Core.Audio;

/// <summary>
/// Represents a single 10ms audio frame with metadata.
/// </summary>
public readonly record struct AudioFrame
{
    /// <summary>
    /// PCM samples (160 samples for 10ms at 16kHz).
    /// </summary>
    public required ReadOnlyMemory<short> Samples { get; init; }

    /// <summary>
    /// Timestamp when this frame was captured (monotonic).
    /// </summary>
    public required long TimestampTicks { get; init; }

    /// <summary>
    /// Whether TTS was playing during this frame (should be excluded from transcription).
    /// </summary>
    public required bool IsTtsActive { get; init; }

    /// <summary>
    /// Frame sequence number for ordering and gap detection.
    /// </summary>
    public required long SequenceNumber { get; init; }

    /// <summary>
    /// Gets the timestamp as a DateTime (UTC).
    /// </summary>
    public DateTime Timestamp => new(TimestampTicks, DateTimeKind.Utc);
}
