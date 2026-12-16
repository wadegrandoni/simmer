namespace Simmer.Core.Audio;

/// <summary>
/// Captures audio from a microphone device and delivers frames to subscribers.
/// </summary>
public interface IAudioCaptureService : IDisposable
{
    /// <summary>
    /// Raised when a new audio frame is captured.
    /// </summary>
    event EventHandler<AudioFrameCapturedEventArgs>? FrameCaptured;

    /// <summary>
    /// Raised when an error occurs during capture.
    /// </summary>
    event EventHandler<AudioCaptureErrorEventArgs>? CaptureError;

    /// <summary>
    /// Gets whether audio capture is currently running.
    /// </summary>
    bool IsCapturing { get; }

    /// <summary>
    /// Gets the currently selected device ID, or null if using default.
    /// </summary>
    string? SelectedDeviceId { get; }

    /// <summary>
    /// Gets the current audio level (0.0 to 1.0) for the most recent frame.
    /// Useful for displaying a level meter.
    /// </summary>
    float CurrentLevel { get; }

    /// <summary>
    /// Gets available audio capture devices.
    /// </summary>
    IReadOnlyList<AudioDeviceInfo> GetAvailableDevices();

    /// <summary>
    /// Selects a specific audio device for capture.
    /// Must be called before StartCapture or while stopped.
    /// </summary>
    /// <param name="deviceId">Device ID from GetAvailableDevices, or null for default.</param>
    void SelectDevice(string? deviceId);

    /// <summary>
    /// Starts capturing audio from the selected device.
    /// </summary>
    void StartCapture();

    /// <summary>
    /// Stops capturing audio.
    /// </summary>
    void StopCapture();
}

/// <summary>
/// Event args for captured audio frames.
/// </summary>
public class AudioFrameCapturedEventArgs : EventArgs
{
    /// <summary>
    /// The captured audio frame.
    /// </summary>
    public required AudioFrame Frame { get; init; }
}

/// <summary>
/// Event args for capture errors.
/// </summary>
public class AudioCaptureErrorEventArgs : EventArgs
{
    /// <summary>
    /// The error message.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// The exception that caused the error, if any.
    /// </summary>
    public Exception? Exception { get; init; }
}

/// <summary>
/// Information about an audio capture device.
/// </summary>
public record AudioDeviceInfo
{
    /// <summary>
    /// Unique identifier for the device.
    /// </summary>
    public required string DeviceId { get; init; }

    /// <summary>
    /// Display name for the device.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Whether this is the default device.
    /// </summary>
    public bool IsDefault { get; init; }
}
