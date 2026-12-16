namespace Simmer.Core.Audio;

/// <summary>
/// Circular buffer storing 60 seconds of audio with timestamp indexing.
/// </summary>
public interface IRingBufferService
{
    /// <summary>
    /// Writes a frame to the buffer.
    /// </summary>
    /// <param name="frame">The audio frame to write.</param>
    void Write(AudioFrame frame);

    /// <summary>
    /// Reads audio from a specific time range.
    /// </summary>
    /// <param name="startTicks">Start timestamp (ticks).</param>
    /// <param name="endTicks">End timestamp (ticks).</param>
    /// <returns>Audio segment if available, null if range is outside buffer.</returns>
    TimestampedAudioSegment? ReadRange(long startTicks, long endTicks);

    /// <summary>
    /// Reads the last N seconds of audio.
    /// </summary>
    /// <param name="seconds">Number of seconds to read.</param>
    /// <returns>Audio segment if available.</returns>
    TimestampedAudioSegment? ReadLastSeconds(double seconds);

    /// <summary>
    /// Current buffer fill level (0.0 to 1.0).
    /// </summary>
    double FillLevel { get; }

    /// <summary>
    /// Oldest available timestamp in the buffer (ticks).
    /// </summary>
    long? OldestTimestampTicks { get; }

    /// <summary>
    /// Newest available timestamp in the buffer (ticks).
    /// </summary>
    long? NewestTimestampTicks { get; }

    /// <summary>
    /// Total number of frames currently in the buffer.
    /// </summary>
    int FrameCount { get; }

    /// <summary>
    /// Clears all buffered audio.
    /// </summary>
    void Clear();
}
