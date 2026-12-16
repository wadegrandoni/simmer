using Simmer.Core.Parrot.Services;

namespace Simmer.Core.Tests.Fakes;

/// <summary>
/// Fake PTT state provider for testing PTT-aware components.
/// </summary>
public sealed class FakePttStateProvider : IPttStateProvider
{
    private bool _isPttHeld;

    /// <inheritdoc />
    public bool IsPttHeld
    {
        get => _isPttHeld;
        set => _isPttHeld = value;
    }

    /// <inheritdoc />
    public PttKeyCode PttKey { get; private set; } = PttKeyCode.LeftControl;

    /// <inheritdoc />
    public bool IsActive => true;

    /// <inheritdoc />
    public event EventHandler<PttStateChangedEventArgs>? PttStateChanged;

    /// <inheritdoc />
    public event EventHandler<PttFocusRestoredEventArgs>? FocusRestored;

    /// <inheritdoc />
    public void SetPttKey(PttKeyCode key) => PttKey = key;

    /// <inheritdoc />
    public void Start() { }

    /// <inheritdoc />
    public void Stop() { }

    /// <inheritdoc />
    public void Dispose() { }

    /// <summary>
    /// Simulates PTT being released.
    /// </summary>
    public void SimulateRelease() => SimulateRelease(DateTime.UtcNow);

    /// <summary>
    /// Simulates PTT being released with a specific timestamp.
    /// </summary>
    public void SimulateRelease(DateTime timestamp)
    {
        _isPttHeld = false;
        PttStateChanged?.Invoke(this, new PttStateChangedEventArgs
        {
            IsPressed = false,
            Timestamp = timestamp
        });
        FocusRestored?.Invoke(this, new PttFocusRestoredEventArgs
        {
            RestoredWindow = IntPtr.Zero,
            Timestamp = timestamp
        });
    }

    /// <summary>
    /// Simulates PTT being pressed.
    /// </summary>
    public void SimulatePress() => SimulatePress(DateTime.UtcNow);

    /// <summary>
    /// Simulates PTT being pressed with a specific timestamp.
    /// </summary>
    public void SimulatePress(DateTime timestamp)
    {
        _isPttHeld = true;
        PttStateChanged?.Invoke(this, new PttStateChangedEventArgs
        {
            IsPressed = true,
            Timestamp = timestamp
        });
    }
}
