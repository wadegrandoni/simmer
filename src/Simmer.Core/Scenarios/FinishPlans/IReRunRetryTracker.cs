using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.FinishPlans;

/// <summary>
/// Tracks re-run racers that need to be rescheduled for provisional re-run starts.
/// </summary>
public interface IReRunRetryTracker
{
    /// <summary>
    /// Enqueues a racer for provisional re-run start later in the race.
    /// </summary>
    /// <param name="bib">The bib of the racer needing a re-run.</param>
    /// <param name="positionWhenInterrupted">The racer's position when their run was interrupted (0-based).</param>
    void EnqueueForReRun(Bib bib, int positionWhenInterrupted);

    /// <summary>
    /// Gets the next racer to start a provisional re-run, if one is scheduled for this position.
    /// </summary>
    /// <param name="currentPosition">Current position in start order (0-based).</param>
    /// <param name="remainingRacers">Number of racers remaining after current position.</param>
    /// <returns>The bib to start provisionally, or null if none scheduled.</returns>
    Bib? GetScheduledReRunStart(int currentPosition, int remainingRacers);

    /// <summary>
    /// Gets all pending re-run starts.
    /// </summary>
    IReadOnlyList<(Bib Bib, int ScheduledAfterPosition)> PendingReRunStarts { get; }
}
