namespace Simmer.Core.Audio;

/// <summary>
/// A contiguous segment of audio extracted from the ring buffer.
/// </summary>
public readonly record struct TimestampedAudioSegment
{
    /// <summary>
    /// PCM audio data (16-bit signed mono 16kHz).
    /// </summary>
    public required short[] Samples { get; init; }

    /// <summary>
    /// Start timestamp of this segment (ticks).
    /// </summary>
    public required long StartTimestampTicks { get; init; }

    /// <summary>
    /// End timestamp of this segment (ticks).
    /// </summary>
    public required long EndTimestampTicks { get; init; }

    /// <summary>
    /// Gets the start timestamp as DateTime (UTC).
    /// </summary>
    public DateTime StartTime => new(StartTimestampTicks, DateTimeKind.Utc);

    /// <summary>
    /// Gets the end timestamp as DateTime (UTC).
    /// </summary>
    public DateTime EndTime => new(EndTimestampTicks, DateTimeKind.Utc);

    /// <summary>
    /// Duration of this segment.
    /// </summary>
    public TimeSpan Duration => TimeSpan.FromTicks(EndTimestampTicks - StartTimestampTicks);

    /// <summary>
    /// Whether any TTS was active during this segment.
    /// </summary>
    public required bool ContainsTtsAudio { get; init; }

    /// <summary>
    /// Number of frames that were marked as TTS-active.
    /// </summary>
    public required int TtsFrameCount { get; init; }

    /// <summary>
    /// Total number of frames in this segment.
    /// </summary>
    public int TotalFrameCount => Samples.Length / AudioFormat.SamplesPerFrame;
}
