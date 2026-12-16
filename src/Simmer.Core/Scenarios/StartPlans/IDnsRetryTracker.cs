using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.StartPlans;

/// <summary>
/// Tracks DNS racers that need to be rescheduled for provisional starts.
/// </summary>
public interface IDnsRetryTracker
{
    /// <summary>
    /// Enqueues a DNS racer for provisional start later in the race.
    /// </summary>
    /// <param name="bib">The bib of the DNS racer.</param>
    /// <param name="originalPosition">The racer's original position in the start order (0-based).</param>
    void EnqueueForRetry(Bib bib, int originalPosition);

    /// <summary>
    /// Gets the next racer to start provisionally, if one is scheduled for this position.
    /// </summary>
    /// <param name="currentPosition">Current position in start order (0-based).</param>
    /// <param name="remainingRacers">Number of racers remaining after current position.</param>
    /// <returns>The bib to start provisionally, or null if none scheduled.</returns>
    Bib? GetScheduledProvisionalStart(int currentPosition, int remainingRacers);

    /// <summary>
    /// Gets all pending provisional starts.
    /// </summary>
    IReadOnlyList<(Bib Bib, int ScheduledAfterPosition)> PendingProvisionalStarts { get; }
}
