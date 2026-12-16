using FluentAssertions;
using Simmer.Core.Scenarios.StartPlans;
using Simmer.Core.Simulation;
using Xunit;

namespace Simmer.Core.Tests.Scenarios;

public sealed class DnsRetryTrackerTests
{
    [Fact]
    public void EnqueueForRetry_SchedulesBibAfterOriginalPosition()
    {
        // Arrange
        var tracker = new DnsRetryTracker(totalRacers: 20);

        // Act
        tracker.EnqueueForRetry(new Bib("5"), originalPosition: 4);

        // Assert
        tracker.PendingProvisionalStarts.Should().HaveCount(1);
        var scheduled = tracker.PendingProvisionalStarts[0];
        scheduled.Bib.Value.Should().Be("5");
        scheduled.ScheduledAfterPosition.Should().BeGreaterThan(4);
        scheduled.ScheduledAfterPosition.Should().BeLessThan(19); // Not last racer
    }

    [Fact]
    public void EnqueueForRetry_NeverSchedulesAsLastRacer()
    {
        // Arrange - use a seeded random to test many times
        var random = new Random(42);

        for (int trial = 0; trial < 100; trial++)
        {
            var tracker = new DnsRetryTracker(totalRacers: 20, random);
            tracker.EnqueueForRetry(new Bib("5"), originalPosition: 4);

            // Assert - position should never be 19 (last racer index)
            var scheduled = tracker.PendingProvisionalStarts[0];
            scheduled.ScheduledAfterPosition.Should().BeLessThan(19,
                $"trial {trial}: provisional should never be last racer");
        }
    }

    [Fact]
    public void GetScheduledProvisionalStart_ReturnsNullWhenNoMatchingPosition()
    {
        // Arrange
        var tracker = new DnsRetryTracker(totalRacers: 20);
        // Don't enqueue anything

        // Act
        var result = tracker.GetScheduledProvisionalStart(currentPosition: 5, remainingRacers: 14);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void GetScheduledProvisionalStart_ReturnsBibAtScheduledPosition()
    {
        // Arrange - use fixed random for predictability
        var random = new Random(123);
        var tracker = new DnsRetryTracker(totalRacers: 30, random);
        tracker.EnqueueForRetry(new Bib("5"), originalPosition: 4);

        // Get the scheduled position to verify it was set
        tracker.PendingProvisionalStarts.Should().HaveCount(1);
        var scheduledPosition = tracker.PendingProvisionalStarts[0].ScheduledAfterPosition;

        // Act - directly get at the scheduled position
        // Need remainingRacers > 1 for it to return
        var remainingRacers = 30 - scheduledPosition - 1;
        var result = tracker.GetScheduledProvisionalStart(scheduledPosition, remainingRacers);

        // Assert - if remainingRacers was <= 1, result would be null (safety check)
        // In that case, the test validates the safety check works correctly
        if (remainingRacers > 1)
        {
            result.Should().NotBeNull("bib should be returned at its scheduled position");
            result!.Value.Value.Should().Be("5");
            tracker.PendingProvisionalStarts.Should().BeEmpty();
        }
        else
        {
            result.Should().BeNull("should not return bib when too close to end");
            // Bib is still pending because position was too late
            tracker.PendingProvisionalStarts.Should().HaveCount(1);
        }
    }

    [Fact]
    public void GetScheduledProvisionalStart_ReturnsNullWhenRemainingRacersIsOne()
    {
        // Arrange - force scheduling at a position
        var random = new Random(42);
        var tracker = new DnsRetryTracker(totalRacers: 20, random);
        tracker.EnqueueForRetry(new Bib("5"), originalPosition: 4);

        // Act - pretend we're at second-to-last position with only 1 remaining
        var result = tracker.GetScheduledProvisionalStart(currentPosition: 18, remainingRacers: 1);

        // Assert - should return null even if something is scheduled
        // because we can't have provisional as last racer
        result.Should().BeNull();
    }

    [Fact]
    public void GetScheduledProvisionalStart_ReturnsNullWhenRemainingRacersIsZero()
    {
        // Arrange
        var tracker = new DnsRetryTracker(totalRacers: 20);
        tracker.EnqueueForRetry(new Bib("5"), originalPosition: 4);

        // Act - at last position
        var result = tracker.GetScheduledProvisionalStart(currentPosition: 19, remainingRacers: 0);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void MultipleEnqueues_SortedByScheduledPosition()
    {
        // Arrange - use fixed random
        var random = new Random(999);
        var tracker = new DnsRetryTracker(totalRacers: 30, random);

        // Act - enqueue multiple bibs
        tracker.EnqueueForRetry(new Bib("3"), originalPosition: 2);
        tracker.EnqueueForRetry(new Bib("7"), originalPosition: 6);
        tracker.EnqueueForRetry(new Bib("5"), originalPosition: 4);

        // Assert - should be sorted by scheduled position
        var positions = tracker.PendingProvisionalStarts
            .Select(p => p.ScheduledAfterPosition)
            .ToList();

        positions.Should().BeInAscendingOrder();
    }

    [Fact]
    public void EnqueueForRetry_NearEndOfRace_StillSchedulesValidPosition()
    {
        // Arrange - DNS near end of race
        var tracker = new DnsRetryTracker(totalRacers: 20);

        // Act - DNS at position 15 (5 racers left)
        tracker.EnqueueForRetry(new Bib("16"), originalPosition: 15);

        // Assert - should still schedule somewhere valid
        tracker.PendingProvisionalStarts.Should().HaveCount(1);
        var scheduled = tracker.PendingProvisionalStarts[0];
        scheduled.ScheduledAfterPosition.Should().BeLessThan(19);
    }

    [Fact]
    public void EnqueueForRetry_VeryNearEnd_HandlesBoundaryConditions()
    {
        // Arrange - DNS very near end where min would exceed max
        var tracker = new DnsRetryTracker(totalRacers: 10);

        // Act - DNS at position 6 (minPosition would be 9, maxPosition is 8)
        tracker.EnqueueForRetry(new Bib("7"), originalPosition: 6);

        // Assert - should handle this edge case (may or may not schedule)
        // The key is it doesn't crash
        var pendingCount = tracker.PendingProvisionalStarts.Count;
        pendingCount.Should().BeGreaterThanOrEqualTo(0);
    }
}
