using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.FinishPlans;

/// <summary>
/// Tracks re-run racers and schedules them for provisional re-run starts later in the race.
/// </summary>
public sealed class ReRunRetryTracker : IReRunRetryTracker
{
    private readonly List<(Bib Bib, int ScheduledAfterPosition)> _pending = new();
    private readonly Random _random;
    private readonly int _totalRacers;

    /// <summary>
    /// Creates a new re-run retry tracker.
    /// </summary>
    /// <param name="totalRacers">Total number of racers in the race (excluding forerunners).</param>
    /// <param name="random">Random number generator (optional, for testability).</param>
    public ReRunRetryTracker(int totalRacers, Random? random = null)
    {
        _totalRacers = totalRacers;
        _random = random ?? new Random();
    }

    /// <inheritdoc />
    public IReadOnlyList<(Bib Bib, int ScheduledAfterPosition)> PendingReRunStarts => _pending;

    /// <inheritdoc />
    public void EnqueueForReRun(Bib bib, int positionWhenInterrupted)
    {
        // Schedule at least 2 positions later (racer needs time to cycle around).
        // Never schedule as last racer (safety requirement).
        var minPosition = positionWhenInterrupted + 2;
        var maxPosition = _totalRacers - 2; // Ensures at least 1 racer remains after re-run

        // If not enough room (e.g., interrupted near end of race), use what space we have
        if (minPosition > maxPosition)
        {
            minPosition = maxPosition;
        }

        // Only schedule if there's a valid position
        if (minPosition <= maxPosition && maxPosition >= 0)
        {
            var scheduledPosition = _random.Next(minPosition, maxPosition + 1);
            _pending.Add((bib, scheduledPosition));
            // Sort by scheduled position so we process them in order
            _pending.Sort((a, b) => a.ScheduledAfterPosition.CompareTo(b.ScheduledAfterPosition));
        }
    }

    /// <inheritdoc />
    public Bib? GetScheduledReRunStart(int currentPosition, int remainingRacers)
    {
        // Don't return re-run if remainingRacers <= 1
        // This ensures re-run start is never the very last racer
        if (remainingRacers <= 1)
            return null;

        // Check if any pending re-run start is scheduled for this position or earlier
        var scheduled = _pending.FirstOrDefault(p => p.ScheduledAfterPosition <= currentPosition);
        if (scheduled.Bib.Value != null)
        {
            _pending.Remove(scheduled);
            return scheduled.Bib;
        }

        return null;
    }
}
