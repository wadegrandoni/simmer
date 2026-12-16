using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.StartPlans;

/// <summary>
/// Defines how a skier approaches and executes their start (normal, DNS, false start, etc.).
/// </summary>
public interface IStartPlan
{
    /// <summary>
    /// Whether this plan will result in the racer actually starting.
    /// If false, the racer never starts (DNS scenario).
    /// </summary>
    bool WillStart { get; }

    /// <summary>
    /// The expected status if WillStart is false.
    /// </summary>
    SkierStatus ExpectedStatusIfNoStart { get; }

    /// <summary>
    /// Executes the start plan for a skier.
    /// </summary>
    /// <param name="skier">The skier state.</param>
    /// <param name="nextSkier">The next skier (for announcements).</param>
    /// <param name="bibsOnCourse">The list of bibs currently on course.</param>
    /// <param name="startSequence">Callback to execute the normal start sequence.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True if the racer started; false if DNS.</returns>
    Task<bool> ExecuteAsync(
        SkierState skier,
        SkierState? nextSkier,
        List<Bib> bibsOnCourse,
        Func<Task> startSequence,
        CancellationToken ct);
}

/// <summary>
/// Provides start plans for skiers based on configuration and scenarios.
/// </summary>
public interface IStartPlanProvider
{
    /// <summary>
    /// Gets the appropriate start plan for a skier.
    /// </summary>
    /// <param name="skier">The skier to get a plan for.</param>
    /// <returns>The start plan to execute.</returns>
    IStartPlan GetPlanFor(SkierState skier);
}
