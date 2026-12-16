using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.StartPlans;

/// <summary>
/// Tracks DNS racers and schedules them for provisional starts later in the race.
/// </summary>
public sealed class DnsRetryTracker : IDnsRetryTracker
{
    private readonly List<(Bib Bib, int ScheduledAfterPosition)> _pending = new();
    private readonly Random _random;
    private readonly int _totalRacers;

    /// <summary>
    /// Creates a new DNS retry tracker.
    /// </summary>
    /// <param name="totalRacers">Total number of racers in the race (excluding forerunners).</param>
    /// <param name="random">Random number generator (optional, for testability).</param>
    public DnsRetryTracker(int totalRacers, Random? random = null)
    {
        _totalRacers = totalRacers;
        _random = random ?? new Random();
    }

    /// <inheritdoc />
    public IReadOnlyList<(Bib Bib, int ScheduledAfterPosition)> PendingProvisionalStarts => _pending;

    /// <inheritdoc />
    public void EnqueueForRetry(Bib bib, int originalPosition)
    {
        // Schedule somewhere between originalPosition + 3 and third-to-last position.
        // Never schedule as second-to-last or last racer (safety requirement).
        // Minimum offset of 3 ensures some racers go before the provisional start.
        var minPosition = originalPosition + 3;
        var maxPosition = _totalRacers - 3; // Ensures at least 2 racers remain after provisional

        // If not enough room (e.g., DNS'd near end of race), use what space we have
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
    public Bib? GetScheduledProvisionalStart(int currentPosition, int remainingRacers)
    {
        // Don't return provisional if remainingRacers <= 1
        // This ensures provisional start is never the very last racer
        // (need at least 2 remaining: one for provisional slot, one for actual last racer)
        if (remainingRacers <= 1)
            return null;

        // Check if any pending provisional start is scheduled for this position or earlier (in case we missed it)
        // Using <= ensures we catch any DNS retry that was scheduled for a position we may have skipped
        var scheduled = _pending.FirstOrDefault(p => p.ScheduledAfterPosition <= currentPosition);
        if (scheduled.Bib.Value != null)
        {
            _pending.Remove(scheduled);
            return scheduled.Bib;
        }

        return null;
    }
}
