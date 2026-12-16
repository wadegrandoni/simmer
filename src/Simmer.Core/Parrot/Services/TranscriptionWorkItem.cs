using Simmer.Core.Parrot.Types;

namespace Simmer.Core.Parrot.Services;

/// <summary>
/// Represents a unit of work for background transcription.
/// </summary>
public sealed class TranscriptionWorkItem
{
    /// <summary>
    /// The window being processed.
    /// </summary>
    public required ParrotWindow Window { get; init; }

    /// <summary>
    /// The audio samples to transcribe (16kHz mono PCM).
    /// </summary>
    public required short[] AudioSamples { get; init; }

    /// <summary>
    /// When the work item was queued.
    /// </summary>
    public DateTime QueuedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    /// Whether PTT was held during the capture.
    /// </summary>
    public bool PttHeld { get; init; }
}
