using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios;

/// <summary>
/// Represents a single step in a scenario.
/// </summary>
public interface IScenarioStep
{
    /// <summary>
    /// Determines if this step can start based on the current context and event.
    /// </summary>
    bool CanStart(ScenarioContext ctx, ScenarioEvent evt);

    /// <summary>
    /// Executes the step's actions.
    /// </summary>
    Task ExecuteAsync(ScenarioContext ctx, CancellationToken ct);
}

/// <summary>
/// Represents an expected outcome that should be verified after scenario completion.
/// </summary>
public interface IOutcomeExpectation
{
    /// <summary>
    /// Human-readable description of the expectation.
    /// </summary>
    string Description { get; }

    /// <summary>
    /// Verifies the expectation against the outcome context.
    /// </summary>
    void Verify(ScenarioOutcomeContext ctx);
}

/// <summary>
/// Event types that can trigger scenario steps.
/// </summary>
public enum ScenarioEventType
{
    /// <summary>
    /// A skier has started (left the gate).
    /// </summary>
    SkierStarted,

    /// <summary>
    /// A skier is currently on course.
    /// </summary>
    SkierOnCourse,

    /// <summary>
    /// A skier has finished (or DNF/DNS).
    /// </summary>
    SkierCompleted,

    /// <summary>
    /// The race has completed.
    /// </summary>
    RaceCompleted
}

/// <summary>
/// Represents a simulation event that can trigger scenario steps.
/// </summary>
/// <param name="Type">The type of event.</param>
/// <param name="Bib">The bib number associated with the event (if applicable).</param>
/// <param name="ElapsedTime">Time elapsed since the skier started (if applicable).</param>
public sealed record ScenarioEvent(
    ScenarioEventType Type,
    Bib? Bib = null,
    TimeSpan? ElapsedTime = null
);

/// <summary>
/// Context provided for outcome verification.
/// </summary>
public sealed class ScenarioOutcomeContext
{
    /// <summary>
    /// The simulation log containing all events.
    /// </summary>
    public required SimulationLog Log { get; init; }

    /// <summary>
    /// The target bib for the scenario.
    /// </summary>
    public required Bib TargetBib { get; init; }

    /// <summary>
    /// List of verification errors found.
    /// </summary>
    public List<string> Errors { get; } = new();
}
