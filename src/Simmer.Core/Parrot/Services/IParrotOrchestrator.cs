using Simmer.Core.Parrot.Types;

namespace Simmer.Core.Parrot.Services;

/// <summary>
/// Coordinates the parrot transcription pipeline:
/// audio capture -> echo cancellation -> ring buffer -> transcription -> scoring.
/// </summary>
public interface IParrotOrchestrator : IDisposable
{
    /// <summary>
    /// Raised when a parrot score is ready (after transcription and scoring complete).
    /// </summary>
    event EventHandler<ParrotScoreEventArgs>? ScoreReady;

    /// <summary>
    /// Raised when transcription is in progress.
    /// </summary>
    event EventHandler<ParrotTranscribingEventArgs>? Transcribing;

    /// <summary>
    /// Raised when an error occurs in the pipeline.
    /// </summary>
    event EventHandler<ParrotErrorEventArgs>? Error;

    /// <summary>
    /// Raised when PTT (push-to-talk) state changes.
    /// </summary>
    event EventHandler<PttStateChangedEventArgs>? PttStateChanged;

    /// <summary>
    /// Gets or sets whether parrot mode is enabled.
    /// </summary>
    bool IsEnabled { get; set; }

    /// <summary>
    /// Gets whether the orchestrator is initialized and ready.
    /// </summary>
    bool IsReady { get; }

    /// <summary>
    /// Gets whether PTT (push-to-talk) is currently held down.
    /// </summary>
    bool IsPttHeld { get; }

    /// <summary>
    /// Gets cumulative statistics.
    /// </summary>
    ParrotStatistics Statistics { get; }

    /// <summary>
    /// Initializes the orchestrator asynchronously.
    /// Loads the speech recognition model and starts audio capture.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a parrot window for an expected call.
    /// Call this when a prompt starts speaking.
    /// </summary>
    /// <param name="expectedCall">The expected operator call.</param>
    /// <param name="promptDuration">Duration of the TTS prompt.</param>
    void OnPromptStarted(ExpectedCall expectedCall, TimeSpan promptDuration);

    /// <summary>
    /// Notifies that a TTS prompt has ended.
    /// Activates the parrot window for the specific prompt and starts the response timer.
    /// </summary>
    /// <param name="timestampTicks">Timestamp when the prompt ended.</param>
    /// <param name="promptId">ID of the prompt that ended, to match the correct window.</param>
    void OnPromptEnded(long timestampTicks, Guid promptId);

    /// <summary>
    /// Resets statistics and clears pending windows.
    /// </summary>
    void Reset();
}

/// <summary>
/// Event args for score ready event.
/// </summary>
public class ParrotScoreEventArgs : EventArgs
{
    public required ParrotScore Score { get; init; }
}

/// <summary>
/// Event args for transcribing event.
/// </summary>
public class ParrotTranscribingEventArgs : EventArgs
{
    public required ParrotWindow Window { get; init; }
}

/// <summary>
/// Event args for error event.
/// </summary>
public class ParrotErrorEventArgs : EventArgs
{
    public required string Message { get; init; }
    public Exception? Exception { get; init; }
}

/// <summary>
/// Cumulative parrot statistics.
/// </summary>
public class ParrotStatistics
{
    public int TotalWindows { get; set; }
    public int PassedWindows { get; set; }
    public int FailedWindows { get; set; }
    public double PassRate => TotalWindows > 0 ? (double)PassedWindows / TotalWindows : 0;

    public void RecordScore(ParrotScore score)
    {
        if (score.Skipped)
            return; // Don't count skipped scores

        TotalWindows++;
        if (score.Passed)
            PassedWindows++;
        else
            FailedWindows++;
    }

    public void Reset()
    {
        TotalWindows = 0;
        PassedWindows = 0;
        FailedWindows = 0;
    }
}
