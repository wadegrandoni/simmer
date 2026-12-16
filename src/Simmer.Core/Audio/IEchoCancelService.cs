namespace Simmer.Core.Audio;

/// <summary>
/// Marks audio frames based on TTS activity for echo cancellation.
/// Uses a gating approach: frames captured during TTS playback are marked
/// to be excluded from transcription.
/// </summary>
public interface IEchoCancelService
{
    /// <summary>
    /// Processes a captured audio frame and marks it with TTS activity status.
    /// </summary>
    /// <param name="frame">The captured audio frame.</param>
    /// <returns>The frame with IsTtsActive flag set appropriately.</returns>
    AudioFrame ProcessFrame(AudioFrame frame);

    /// <summary>
    /// Notifies that TTS playback has started.
    /// </summary>
    /// <param name="timestampTicks">Timestamp when TTS started (ticks).</param>
    void NotifyTtsStarted(long timestampTicks);

    /// <summary>
    /// Notifies that TTS playback has ended.
    /// </summary>
    /// <param name="timestampTicks">Timestamp when TTS ended (ticks).</param>
    void NotifyTtsEnded(long timestampTicks);

    /// <summary>
    /// Gets or sets the buffer time (in milliseconds) to extend TTS suppression
    /// after playback ends. Accounts for room reverb/delay.
    /// </summary>
    int PostTtsBufferMs { get; set; }

    /// <summary>
    /// Gets or sets the buffer time (in milliseconds) to start TTS suppression
    /// before playback begins. Accounts for potential latency misalignment.
    /// </summary>
    int PreTtsBufferMs { get; set; }

    /// <summary>
    /// Whether TTS is currently playing.
    /// </summary>
    bool IsTtsActive { get; }

    /// <summary>
    /// Resets the TTS state.
    /// </summary>
    void Reset();
}
