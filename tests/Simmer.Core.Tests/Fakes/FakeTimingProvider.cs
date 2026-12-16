using Simmer.Core.Timing;

namespace Simmer.Core.Tests.Fakes;

/// <summary>
/// Fake timing provider that counts pulses without sending actual keypresses.
/// </summary>
public sealed class FakeTimingProvider : ITimingProvider
{
    /// <summary>
    /// Number of start pulses sent.
    /// </summary>
    public int StartPulses { get; private set; }

    /// <summary>
    /// Number of finish pulses sent.
    /// </summary>
    public int FinishPulses { get; private set; }

    /// <summary>
    /// Number of save keystrokes sent.
    /// </summary>
    public int SaveKeystrokes { get; private set; }

    /// <summary>
    /// Controls whether pulses return success. Default is true.
    /// </summary>
    public bool SimulatePulseSuccess { get; set; } = true;

    /// <inheritdoc />
    public bool SendStartPulse()
    {
        StartPulses++;
        return SimulatePulseSuccess;
    }

    /// <inheritdoc />
    public bool SendFinishPulse()
    {
        FinishPulses++;
        return SimulatePulseSuccess;
    }

    /// <inheritdoc />
    public Task<bool> SendStartPulseAsync()
    {
        return Task.FromResult(SendStartPulse());
    }

    /// <inheritdoc />
    public Task<bool> SendFinishPulseAsync()
    {
        return Task.FromResult(SendFinishPulse());
    }

    /// <inheritdoc />
    public bool SendSaveKeystroke()
    {
        SaveKeystrokes++;
        return true;
    }

    /// <inheritdoc />
    public bool IsTargetWindowAvailable() => true;

    /// <inheritdoc />
    public string? GetTargetWindowTitle() => "Fake Split Second";

    /// <summary>
    /// Resets the pulse counters.
    /// </summary>
    public void Reset()
    {
        StartPulses = 0;
        FinishPulses = 0;
        SaveKeystrokes = 0;
    }
}
