namespace Simmer.Core.Parrot.Types;

/// <summary>
/// Result from the transcription service.
/// </summary>
public readonly record struct TranscriptionResult
{
    /// <summary>
    /// The transcribed text.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Time taken for transcription processing.
    /// </summary>
    public required TimeSpan ProcessingTime { get; init; }

    /// <summary>
    /// Whether transcription completed successfully.
    /// </summary>
    public required bool Success { get; init; }

    /// <summary>
    /// Error message if transcription failed.
    /// </summary>
    public string? Error { get; init; }

    /// <summary>
    /// Whether PTT (Push-To-Talk) was held during the transcription window.
    /// Used for JuryRadio calls that require PTT.
    /// </summary>
    public bool PttHeld { get; init; }

    /// <summary>
    /// Creates an empty successful result.
    /// </summary>
    public static TranscriptionResult Empty => new()
    {
        Text = string.Empty,
        ProcessingTime = TimeSpan.Zero,
        Success = true
    };

    /// <summary>
    /// Creates a failed result with the given error message.
    /// </summary>
    public static TranscriptionResult Failed(string error) => new()
    {
        Text = string.Empty,
        ProcessingTime = TimeSpan.Zero,
        Success = false,
        Error = error
    };
}
