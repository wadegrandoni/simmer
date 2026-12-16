namespace Simmer.Core.Parrot.Services;

/// <summary>
/// Virtual key codes for PTT key configuration.
/// </summary>
public enum PttKeyCode
{
    /// <summary>
    /// CapsLock key (default PTT).
    /// </summary>
    CapsLock = 0x14,

    /// <summary>
    /// F9 key.
    /// </summary>
    F9 = 0x78,

    /// <summary>
    /// F10 key.
    /// </summary>
    F10 = 0x79,

    /// <summary>
    /// Right Control key.
    /// </summary>
    RightControl = 0xA3,

    /// <summary>
    /// Left Control key.
    /// </summary>
    LeftControl = 0xA2,

    /// <summary>
    /// Space bar.
    /// </summary>
    Space = 0x20,

    /// <summary>
    /// Left Alt key.
    /// </summary>
    LeftAlt = 0xA4,

    /// <summary>
    /// Left Windows key.
    /// </summary>
    LeftWin = 0x5B
}

/// <summary>
/// Provides PTT (Push-To-Talk) state detection via global keyboard hook.
/// </summary>
public interface IPttStateProvider : IDisposable
{
    /// <summary>
    /// Gets whether the PTT key is currently held down.
    /// </summary>
    bool IsPttHeld { get; }

    /// <summary>
    /// Raised when PTT state changes (pressed or released).
    /// </summary>
    event EventHandler<PttStateChangedEventArgs>? PttStateChanged;

    /// <summary>
    /// Raised when focus has been restored to the previous window after PTT release.
    /// Use this event to coordinate timing operations that depend on focus restoration.
    /// </summary>
    event EventHandler<PttFocusRestoredEventArgs>? FocusRestored;

    /// <summary>
    /// Sets the key that acts as PTT.
    /// </summary>
    /// <param name="key">The key to use as PTT.</param>
    void SetPttKey(PttKeyCode key);

    /// <summary>
    /// Gets the currently configured PTT key.
    /// </summary>
    PttKeyCode PttKey { get; }

    /// <summary>
    /// Starts listening for PTT key events.
    /// </summary>
    void Start();

    /// <summary>
    /// Stops listening for PTT key events.
    /// </summary>
    void Stop();

    /// <summary>
    /// Gets whether the hook is currently active.
    /// </summary>
    bool IsActive { get; }
}

/// <summary>
/// Event args for PTT state changes.
/// </summary>
public class PttStateChangedEventArgs : EventArgs
{
    /// <summary>
    /// Whether PTT is now pressed (true) or released (false).
    /// </summary>
    public required bool IsPressed { get; init; }

    /// <summary>
    /// Timestamp when the state changed.
    /// </summary>
    public required DateTime Timestamp { get; init; }
}

/// <summary>
/// Event args for focus restoration after PTT release.
/// </summary>
public class PttFocusRestoredEventArgs : EventArgs
{
    /// <summary>
    /// Handle of the window that focus was restored to.
    /// </summary>
    public required IntPtr RestoredWindow { get; init; }

    /// <summary>
    /// Timestamp when focus was restored.
    /// </summary>
    public required DateTime Timestamp { get; init; }
}
