using Simmer.Core.Simulation;
using Simmer.Core.Speech;
using Simmer.Core.Timing;

namespace Simmer.Core.Scenarios.FinishPlans;

/// <summary>
/// Context containing dependencies needed by finish plans.
/// </summary>
public sealed class FinishPlanContext
{
    /// <summary>
    /// Speech service for TTS calls.
    /// </summary>
    public required IRaceSpeechService SpeechService { get; init; }

    /// <summary>
    /// Timing provider for sending pulses.
    /// </summary>
    public required ITimingProvider TimingProvider { get; init; }

    /// <summary>
    /// Race configuration.
    /// </summary>
    public required RaceConfiguration Config { get; init; }

    /// <summary>
    /// Simulation log for recording events.
    /// </summary>
    public required SimulationLog Log { get; init; }

    /// <summary>
    /// Random number generator for delays.
    /// </summary>
    public required Random Random { get; init; }

    /// <summary>
    /// Callback to wait if simulation is paused.
    /// </summary>
    public required Func<Task> WaitIfPaused { get; init; }

    /// <summary>
    /// Callback to raise status message.
    /// </summary>
    public required Action<string> RaiseStatusMessage { get; init; }
}
