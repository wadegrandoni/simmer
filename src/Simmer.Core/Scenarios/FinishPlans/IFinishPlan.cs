using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.FinishPlans;

/// <summary>
/// Defines how a skier finishes their run (normal finish, DNF, DNS, etc.).
/// </summary>
public interface IFinishPlan
{
    /// <summary>
    /// Whether this plan will result in a finish time being recorded.
    /// </summary>
    bool WillRecordFinish { get; }

    /// <summary>
    /// The expected status after this plan executes.
    /// </summary>
    SkierStatus ExpectedStatus { get; }

    /// <summary>
    /// Executes the finish plan for a skier.
    /// </summary>
    /// <param name="skier">The skier state.</param>
    /// <param name="plannedRunTime">The planned run time for this skier.</param>
    /// <param name="bibsOnCourse">The list of bibs currently on course (for removal).</param>
    /// <param name="ct">Cancellation token.</param>
    Task ExecuteAsync(SkierState skier, TimeSpan plannedRunTime, List<Bib> bibsOnCourse, CancellationToken ct);
}

/// <summary>
/// Provides finish plans for skiers based on configuration and scenarios.
/// </summary>
public interface IFinishPlanProvider
{
    /// <summary>
    /// Gets the appropriate finish plan for a skier.
    /// </summary>
    /// <param name="skier">The skier to get a plan for.</param>
    /// <returns>The finish plan to execute.</returns>
    IFinishPlan GetPlanFor(SkierState skier);
}
