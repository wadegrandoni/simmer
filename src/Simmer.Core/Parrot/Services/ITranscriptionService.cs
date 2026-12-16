using Simmer.Core.Parrot.Types;

namespace Simmer.Core.Parrot.Services;

/// <summary>
/// Provides speech-to-text transcription of operator calls.
/// </summary>
public interface ITranscriptionService : IDisposable
{
    /// <summary>
    /// Gets whether the model is loaded and ready for transcription.
    /// </summary>
    bool IsReady { get; }

    /// <summary>
    /// Loads the model. Must be called before <see cref="TranscribeAsync"/>.
    /// </summary>
    /// <param name="modelDirectory">Folder containing the model files.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task InitializeAsync(string modelDirectory, CancellationToken cancellationToken = default);

    /// <summary>
    /// Transcribes audio samples to text. Safe to call from several threads at once.
    /// </summary>
    /// <param name="samples">Audio samples in 16kHz mono 16-bit PCM format.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<TranscriptionResult> TranscribeAsync(short[] samples, CancellationToken cancellationToken = default);
}
