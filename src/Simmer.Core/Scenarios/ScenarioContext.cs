using Simmer.Core.Parrot.Services;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Scenarios.FinishPlans;
using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios;

/// <summary>
/// Runtime context for scenario execution.
/// </summary>
public sealed class ScenarioContext
{
    private readonly List<DsqInfo> _dsqInfos = new();

    /// <summary>
    /// The parrot orchestrator for registering expected operator responses.
    /// </summary>
    public required IParrotOrchestrator Parrot { get; init; }

    /// <summary>
    /// The prompt player for TTS output.
    /// </summary>
    public required IPromptPlayer Prompts { get; init; }

    /// <summary>
    /// The simulation log for recording events.
    /// </summary>
    public required SimulationLog Log { get; init; }

    /// <summary>
    /// Hooks into the race simulator for modifying race state.
    /// </summary>
    public required IRaceSimulatorHooks SimulatorHooks { get; init; }

    /// <summary>
    /// Cancellation token for the simulation.
    /// </summary>
    public required CancellationToken CancellationToken { get; init; }

    /// <summary>
    /// The target bib for this scenario instance.
    /// </summary>
    public required Bib TargetBib { get; init; }

    /// <summary>
    /// Gets the list of DSQ'd racers with their details.
    /// </summary>
    public IReadOnlyList<DsqInfo> DsqInfos => _dsqInfos;

    /// <summary>
    /// Adds DSQ info for a racer. Called when a DSQ is announced.
    /// </summary>
    public void AddDsqInfo(DsqInfo dsqInfo)
    {
        _dsqInfos.Add(dsqInfo);
    }
}

/// <summary>
/// Hooks into the race simulator for scenario-driven state changes.
/// </summary>
public interface IRaceSimulatorHooks
{
    /// <summary>
    /// Marks a skier as DNF (Did Not Finish).
    /// </summary>
    /// <param name="bib">The bib number to mark as DNF.</param>
    /// <param name="reason">The reason for the DNF.</param>
    /// <param name="ct">Cancellation token.</param>
    Task MarkDnfAsync(Bib bib, string reason, CancellationToken ct);

    /// <summary>
    /// Marks a skier as DNS (Did Not Start).
    /// </summary>
    /// <param name="bib">The bib number to mark as DNS.</param>
    /// <param name="reason">The reason for the DNS.</param>
    /// <param name="ct">Cancellation token.</param>
    Task MarkDnsAsync(Bib bib, string reason, CancellationToken ct);

    /// <summary>
    /// Removes a bib from the on-course list.
    /// </summary>
    /// <param name="bib">The bib to remove.</param>
    void RemoveFromCourse(Bib bib);

    /// <summary>
    /// Signals that a racer has completed (finished or DNF/DNS).
    /// This unblocks any full interval wait.
    /// </summary>
    void SignalRacerCompleted();

    /// <summary>
    /// Marks a skier as temporarily out of race pending a provisional re-run.
    /// Does not add to the announced DNF list.
    /// </summary>
    /// <param name="bib">The bib number to mark.</param>
    /// <param name="reason">The reason for the re-run.</param>
    /// <param name="ct">Cancellation token.</param>
    Task MarkReRunPendingAsync(Bib bib, string reason, CancellationToken ct);
}

/// <summary>
/// Request to play a TTS prompt with optional expected operator response.
/// </summary>
/// <param name="Persona">The persona speaking (Starter, Finish, Jury).</param>
/// <param name="Text">The text to speak via TTS.</param>
/// <param name="Expected">The expected operator response (null if no response expected).</param>
public sealed record PromptRequest(
    string Persona,
    string Text,
    ExpectedCall? Expected
);

/// <summary>
/// Interface for playing TTS prompts and registering expected responses.
/// </summary>
public interface IPromptPlayer
{
    /// <summary>
    /// Plays a TTS prompt and optionally registers an expected response with Parrot.
    /// </summary>
    Task PlayAsync(PromptRequest request, CancellationToken ct = default);
}
