using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.StartPlans;

/// <summary>
/// Default start plan - racer executes normal start sequence.
/// </summary>
public sealed class DefaultStartPlan : IStartPlan
{
    /// <inheritdoc />
    public bool WillStart => true;

    /// <inheritdoc />
    public SkierStatus ExpectedStatusIfNoStart => SkierStatus.NotStarted;

    /// <inheritdoc />
    public async Task<bool> ExecuteAsync(
        SkierState skier,
        SkierState? nextSkier,
        List<Bib> bibsOnCourse,
        Func<Task> startSequence,
        CancellationToken ct)
    {
        await startSequence();
        return true;
    }
}
