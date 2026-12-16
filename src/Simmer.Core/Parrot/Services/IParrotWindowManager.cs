using Simmer.Core.Audio;
using Simmer.Core.Parrot.Types;

namespace Simmer.Core.Parrot.Services;

/// <summary>
/// Manages parrot window lifecycle: creation, activation, audio capture, and completion.
/// </summary>
public interface IParrotWindowManager
{
    /// <summary>
    /// Raised when a window is ready for transcription.
    /// </summary>
    event EventHandler<ParrotWindowReadyEventArgs>? WindowReady;

    /// <summary>
    /// Raised when a window is activated (starts capturing).
    /// </summary>
    event EventHandler<ParrotWindowEventArgs>? WindowActivated;

    /// <summary>
    /// Gets the currently active window, if any.
    /// </summary>
    ParrotWindow? ActiveWindow { get; }

    /// <summary>
    /// Gets the number of windows in the queue.
    /// </summary>
    int QueuedWindowCount { get; }

    /// <summary>
    /// Returns true if there are any pending or active windows.
    /// Used to determine if audio capture should continue.
    /// </summary>
    bool HasPendingWindows { get; }

    /// <summary>
    /// Creates a new parrot window for an expected operator call.
    /// The window will be queued if another window is active.
    /// </summary>
    /// <param name="expectedCall">The expected call to verify.</param>
    /// <param name="promptDuration">Duration of the TTS prompt.</param>
    /// <returns>The created window.</returns>
    ParrotWindow CreateWindow(ExpectedCall expectedCall, TimeSpan promptDuration);

    /// <summary>
    /// Called when a prompt ends to activate the window for that specific prompt.
    /// </summary>
    /// <param name="promptEndTimeTicks">Timestamp when the prompt ended.</param>
    /// <param name="promptId">ID of the prompt that ended, to match the correct window.</param>
    void OnPromptEnded(long promptEndTimeTicks, Guid promptId);

    /// <summary>
    /// Extracts audio from the ring buffer for the active window and closes it.
    /// Should be called when the window duration has elapsed.
    /// </summary>
    /// <param name="ringBuffer">The audio ring buffer to extract from.</param>
    void CloseActiveWindow(IRingBufferService ringBuffer);

    /// <summary>
    /// Marks a window as completed with a score.
    /// </summary>
    /// <param name="windowId">ID of the window to complete.</param>
    /// <param name="score">The scoring result.</param>
    void CompleteWindow(Guid windowId, ParrotScore score);

    /// <summary>
    /// Resets the manager, clearing all windows.
    /// </summary>
    void Reset();

    /// <summary>
    /// Aborts the active window without transcription.
    /// Called when overlapping TTS is detected.
    /// </summary>
    /// <returns>The aborted window, or null if none was active.</returns>
    ParrotWindow? AbortActiveWindow();

    /// <summary>
    /// Clears all pending windows in the queue.
    /// </summary>
    void ClearPendingWindows();

    /// <summary>
    /// Gets all pending windows and clears the queue.
    /// Used to fire skip scores when overlap is detected.
    /// </summary>
    IReadOnlyList<ParrotWindow> GetAndClearPendingWindows();
}

/// <summary>
/// Event args for window activation.
/// </summary>
public class ParrotWindowEventArgs : EventArgs
{
    public required ParrotWindow Window { get; init; }
}

/// <summary>
/// Event args for window ready for transcription.
/// </summary>
public class ParrotWindowReadyEventArgs : EventArgs
{
    public required ParrotWindow Window { get; init; }
    public required short[] AudioSamples { get; init; }
}
