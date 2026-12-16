namespace Simmer.Core.Audio;

/// <summary>
/// TTS-gating based echo cancellation service.
/// Marks audio frames captured during TTS playback (plus buffer windows)
/// so they can be excluded from transcription.
/// </summary>
public class EchoCancelService : IEchoCancelService
{
    private readonly object _lock = new();
    private long? _ttsStartTicks;
    private long? _ttsEndTicks;

    /// <inheritdoc />
    public int PostTtsBufferMs { get; set; } = 50;

    /// <inheritdoc />
    public int PreTtsBufferMs { get; set; } = 50;

    /// <inheritdoc />
    public bool IsTtsActive
    {
        get
        {
            lock (_lock)
            {
                if (_ttsStartTicks == null)
                    return false;

                // TTS is active if started but not yet ended
                return _ttsEndTicks == null;
            }
        }
    }

    /// <inheritdoc />
    public AudioFrame ProcessFrame(AudioFrame frame)
    {
        bool isTtsActiveForFrame;

        lock (_lock)
        {
            isTtsActiveForFrame = IsTtsActiveAt(frame.TimestampTicks);
        }

        // Return frame with updated TTS flag
        return frame with { IsTtsActive = isTtsActiveForFrame };
    }

    /// <inheritdoc />
    public void NotifyTtsStarted(long timestampTicks)
    {
        lock (_lock)
        {
            _ttsStartTicks = timestampTicks;
            _ttsEndTicks = null; // Clear end time when new TTS starts
        }
    }

    /// <inheritdoc />
    public void NotifyTtsEnded(long timestampTicks)
    {
        lock (_lock)
        {
            _ttsEndTicks = timestampTicks;
        }
    }

    /// <inheritdoc />
    public void Reset()
    {
        lock (_lock)
        {
            _ttsStartTicks = null;
            _ttsEndTicks = null;
        }
    }

    /// <summary>
    /// Determines if TTS was active at the given timestamp.
    /// </summary>
    private bool IsTtsActiveAt(long timestampTicks)
    {
        if (_ttsStartTicks == null)
            return false;

        var preBufferTicks = TimeSpan.FromMilliseconds(PreTtsBufferMs).Ticks;
        var postBufferTicks = TimeSpan.FromMilliseconds(PostTtsBufferMs).Ticks;

        // Effective TTS window starts slightly before actual start
        var effectiveStartTicks = _ttsStartTicks.Value - preBufferTicks;

        // If TTS has ended, check if we're within the post-buffer window
        if (_ttsEndTicks != null)
        {
            var effectiveEndTicks = _ttsEndTicks.Value + postBufferTicks;
            return timestampTicks >= effectiveStartTicks && timestampTicks <= effectiveEndTicks;
        }

        // TTS is still playing
        return timestampTicks >= effectiveStartTicks;
    }
}
