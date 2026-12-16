namespace Simmer.Core.Audio;

/// <summary>
/// Thread-safe circular buffer for 60 seconds of 16kHz mono audio.
/// </summary>
public class RingBufferService : IRingBufferService
{
    private readonly short[] _sampleBuffer;
    private readonly FrameMetadata[] _frameMetadata;
    private readonly int _maxFrames;
    private readonly object _lock = new();

    private int _writeIndex;
    private int _frameCount;

    /// <summary>
    /// Creates a new ring buffer with default 60 second capacity.
    /// </summary>
    public RingBufferService() : this(AudioFormat.BufferDurationSeconds)
    {
    }

    /// <summary>
    /// Creates a new ring buffer with specified duration in seconds.
    /// </summary>
    /// <param name="durationSeconds">Buffer duration in seconds.</param>
    public RingBufferService(int durationSeconds)
    {
        var totalSamples = AudioFormat.SampleRate * durationSeconds;
        _maxFrames = totalSamples / AudioFormat.SamplesPerFrame;
        _sampleBuffer = new short[totalSamples];
        _frameMetadata = new FrameMetadata[_maxFrames];
    }

    /// <inheritdoc />
    public double FillLevel
    {
        get
        {
            lock (_lock)
            {
                return (double)_frameCount / _maxFrames;
            }
        }
    }

    /// <inheritdoc />
    public int FrameCount
    {
        get
        {
            lock (_lock)
            {
                return _frameCount;
            }
        }
    }

    /// <inheritdoc />
    public long? OldestTimestampTicks
    {
        get
        {
            lock (_lock)
            {
                if (_frameCount == 0) return null;
                var oldestIndex = GetOldestFrameIndex();
                return _frameMetadata[oldestIndex].TimestampTicks;
            }
        }
    }

    /// <inheritdoc />
    public long? NewestTimestampTicks
    {
        get
        {
            lock (_lock)
            {
                if (_frameCount == 0) return null;
                var newestIndex = GetNewestFrameIndex();
                return _frameMetadata[newestIndex].TimestampTicks;
            }
        }
    }

    /// <inheritdoc />
    public void Write(AudioFrame frame)
    {
        if (frame.Samples.Length != AudioFormat.SamplesPerFrame)
            throw new ArgumentException($"Frame must contain {AudioFormat.SamplesPerFrame} samples", nameof(frame));

        lock (_lock)
        {
            // Copy samples to buffer
            var bufferOffset = _writeIndex * AudioFormat.SamplesPerFrame;
            frame.Samples.Span.CopyTo(_sampleBuffer.AsSpan(bufferOffset, AudioFormat.SamplesPerFrame));

            // Store metadata
            _frameMetadata[_writeIndex] = new FrameMetadata
            {
                TimestampTicks = frame.TimestampTicks,
                IsTtsActive = frame.IsTtsActive,
                SequenceNumber = frame.SequenceNumber
            };

            // Advance write position (circular)
            _writeIndex = (_writeIndex + 1) % _maxFrames;
            _frameCount = Math.Min(_frameCount + 1, _maxFrames);
        }
    }

    /// <inheritdoc />
    public TimestampedAudioSegment? ReadRange(long startTicks, long endTicks)
    {
        if (startTicks >= endTicks)
            return null;

        lock (_lock)
        {
            if (_frameCount == 0) return null;

            var oldestTicks = _frameMetadata[GetOldestFrameIndex()].TimestampTicks;
            var newestTicks = _frameMetadata[GetNewestFrameIndex()].TimestampTicks;

            // Check if requested range is within buffer
            if (endTicks < oldestTicks || startTicks > newestTicks)
                return null;

            // Clamp to available range
            startTicks = Math.Max(startTicks, oldestTicks);
            endTicks = Math.Min(endTicks, newestTicks + TimeSpan.FromMilliseconds(AudioFormat.FrameDurationMs).Ticks);

            // Find frame indices
            var startFrameIndex = FindFrameIndexForTimestamp(startTicks);
            var endFrameIndex = FindFrameIndexForTimestamp(endTicks);

            if (startFrameIndex < 0 || endFrameIndex < 0)
                return null;

            return ExtractSegment(startFrameIndex, endFrameIndex);
        }
    }

    /// <inheritdoc />
    public TimestampedAudioSegment? ReadLastSeconds(double seconds)
    {
        lock (_lock)
        {
            if (_frameCount == 0) return null;

            var framesToRead = Math.Min(
                (int)(seconds * 1000 / AudioFormat.FrameDurationMs),
                _frameCount
            );

            if (framesToRead == 0)
                return null;

            var endIndex = GetNewestFrameIndex();
            var startIndex = (endIndex - framesToRead + 1 + _maxFrames) % _maxFrames;

            return ExtractSegment(startIndex, endIndex);
        }
    }

    /// <inheritdoc />
    public void Clear()
    {
        lock (_lock)
        {
            _writeIndex = 0;
            _frameCount = 0;
            Array.Clear(_sampleBuffer);
            Array.Clear(_frameMetadata);
        }
    }

    private int GetOldestFrameIndex()
    {
        // If buffer is full, oldest is at write index
        // If not full, oldest is at 0
        return _frameCount == _maxFrames
            ? _writeIndex
            : 0;
    }

    private int GetNewestFrameIndex()
    {
        // Newest is one before write index
        return (_writeIndex - 1 + _maxFrames) % _maxFrames;
    }

    private int FindFrameIndexForTimestamp(long targetTicks)
    {
        // Linear search through frames (could be optimized with binary search)
        var oldestIndex = GetOldestFrameIndex();

        for (int i = 0; i < _frameCount; i++)
        {
            var frameIndex = (oldestIndex + i) % _maxFrames;
            var frameTicks = _frameMetadata[frameIndex].TimestampTicks;
            var frameEndTicks = frameTicks + TimeSpan.FromMilliseconds(AudioFormat.FrameDurationMs).Ticks;

            if (targetTicks >= frameTicks && targetTicks < frameEndTicks)
                return frameIndex;

            // If we've passed the target, return previous frame
            if (frameTicks > targetTicks && i > 0)
                return (oldestIndex + i - 1 + _maxFrames) % _maxFrames;
        }

        // Return newest if target is after all frames
        return GetNewestFrameIndex();
    }

    private TimestampedAudioSegment ExtractSegment(int startIndex, int endIndex)
    {
        // Calculate number of frames
        int frameCountToExtract;
        if (endIndex >= startIndex)
        {
            frameCountToExtract = endIndex - startIndex + 1;
        }
        else
        {
            // Wraparound case
            frameCountToExtract = (_maxFrames - startIndex) + endIndex + 1;
        }

        var samples = new short[frameCountToExtract * AudioFormat.SamplesPerFrame];
        var containsTts = false;
        var ttsFrameCount = 0;

        // Copy frames
        for (int i = 0; i < frameCountToExtract; i++)
        {
            var frameIndex = (startIndex + i) % _maxFrames;
            var srcOffset = frameIndex * AudioFormat.SamplesPerFrame;
            var dstOffset = i * AudioFormat.SamplesPerFrame;

            Array.Copy(_sampleBuffer, srcOffset, samples, dstOffset, AudioFormat.SamplesPerFrame);

            if (_frameMetadata[frameIndex].IsTtsActive)
            {
                containsTts = true;
                ttsFrameCount++;
            }
        }

        return new TimestampedAudioSegment
        {
            Samples = samples,
            StartTimestampTicks = _frameMetadata[startIndex].TimestampTicks,
            EndTimestampTicks = _frameMetadata[endIndex].TimestampTicks +
                                TimeSpan.FromMilliseconds(AudioFormat.FrameDurationMs).Ticks,
            ContainsTtsAudio = containsTts,
            TtsFrameCount = ttsFrameCount
        };
    }

    private record struct FrameMetadata
    {
        public long TimestampTicks { get; init; }
        public bool IsTtsActive { get; init; }
        public long SequenceNumber { get; init; }
    }
}
