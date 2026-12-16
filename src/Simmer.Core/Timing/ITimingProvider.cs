namespace Simmer.Core.Timing;

public interface ITimingProvider
{
    /// <summary>
    /// Sends a start pulse to the timing system.
    /// </summary>
    /// <returns>True if the pulse was successfully sent, false if focus acquisition failed.</returns>
    bool SendStartPulse();

    /// <summary>
    /// Sends a finish pulse to the timing system.
    /// </summary>
    /// <returns>True if the pulse was successfully sent, false if focus acquisition failed.</returns>
    bool SendFinishPulse();

    /// <summary>
    /// Sends a start pulse to the timing system asynchronously.
    /// </summary>
    /// <returns>True if the pulse was successfully sent, false if focus acquisition failed.</returns>
    Task<bool> SendStartPulseAsync();

    /// <summary>
    /// Sends a finish pulse to the timing system asynchronously.
    /// </summary>
    /// <returns>True if the pulse was successfully sent, false if focus acquisition failed.</returns>
    Task<bool> SendFinishPulseAsync();

    /// <summary>
    /// Sends a save keystroke to the timing system.
    /// </summary>
    /// <returns>True if the keystroke was sent, false if the window was not found.</returns>
    bool SendSaveKeystroke();

    /// <summary>
    /// Checks if the target timing window is available.
    /// </summary>
    bool IsTargetWindowAvailable();

    /// <summary>
    /// Gets the title of the target timing window.
    /// </summary>
    string? GetTargetWindowTitle();
}
