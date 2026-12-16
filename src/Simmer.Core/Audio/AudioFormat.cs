namespace Simmer.Core.Audio;

/// <summary>
/// Standard audio format constants for the parrot transcription pipeline.
/// Speech recognition requires 16kHz mono audio.
/// </summary>
public static class AudioFormat
{
    /// <summary>
    /// Sample rate in Hz (16kHz for speech recognition).
    /// </summary>
    public const int SampleRate = 16000;

    /// <summary>
    /// Number of audio channels (mono).
    /// </summary>
    public const int Channels = 1;

    /// <summary>
    /// Bits per sample for PCM audio.
    /// </summary>
    public const int BitsPerSample = 16;

    /// <summary>
    /// Frame duration in milliseconds (10ms for AEC stability).
    /// </summary>
    public const int FrameDurationMs = 10;

    /// <summary>
    /// Number of samples per frame (160 samples = 10ms at 16kHz).
    /// </summary>
    public const int SamplesPerFrame = SampleRate * FrameDurationMs / 1000; // 160

    /// <summary>
    /// Bytes per sample (2 bytes for 16-bit audio).
    /// </summary>
    public const int BytesPerSample = BitsPerSample / 8; // 2

    /// <summary>
    /// Bytes per frame (320 bytes = 160 samples * 2 bytes).
    /// </summary>
    public const int BytesPerFrame = SamplesPerFrame * BytesPerSample; // 320

    /// <summary>
    /// Ring buffer duration in seconds.
    /// </summary>
    public const int BufferDurationSeconds = 60;

    /// <summary>
    /// Total samples in the ring buffer (960,000 samples = 60 seconds).
    /// </summary>
    public const int TotalBufferSamples = SampleRate * BufferDurationSeconds; // 960,000

    /// <summary>
    /// Total frames in the ring buffer (6,000 frames = 60 seconds).
    /// </summary>
    public const int TotalBufferFrames = TotalBufferSamples / SamplesPerFrame; // 6,000

    /// <summary>
    /// Total bytes for the ring buffer (~1.9MB).
    /// </summary>
    public const int TotalBufferBytes = TotalBufferSamples * BytesPerSample; // 1,920,000
}
