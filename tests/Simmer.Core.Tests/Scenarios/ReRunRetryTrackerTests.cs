using FluentAssertions;
using Simmer.Core.Scenarios.FinishPlans;
using Simmer.Core.Simulation;
using Xunit;

namespace Simmer.Core.Tests.Scenarios;

public sealed class ReRunRetryTrackerTests
{
    [Fact]
    public void EnqueueForReRun_SchedulesBibAfterOriginalPosition()
    {
        // Arrange
        var tracker = new ReRunRetryTracker(totalRacers: 20);

        // Act
        tracker.EnqueueForReRun(new Bib("5"), positionWhenInterrupted: 4);

        // Assert
        tracker.PendingReRunStarts.Should().HaveCount(1);
        var scheduled = tracker.PendingReRunStarts[0];
        scheduled.Bib.Value.Should().Be("5");
        scheduled.ScheduledAfterPosition.Should().BeGreaterThan(4);
        scheduled.ScheduledAfterPosition.Should().BeLessThan(19); // Not last racer
    }

    [Fact]
    public void EnqueueForReRun_NeverSchedulesAsLastRacer()
    {
        // Arrange - use a seeded random to test many times
        var random = new Random(42);

        for (int trial = 0; trial < 100; trial++)
        {
            var tracker = new ReRunRetryTracker(totalRacers: 20, random);
            tracker.EnqueueForReRun(new Bib("5"), positionWhenInterrupted: 4);

            // Assert - position should never be 19 (last racer index)
            var scheduled = tracker.PendingReRunStarts[0];
            scheduled.ScheduledAfterPosition.Should().BeLessThan(19,
                $"trial {trial}: provisional re-run should never be last racer");
        }
    }

    [Fact]
    public void EnqueueForReRun_MinimumTwoPositionsLater()
    {
        // Arrange - use a seeded random for deterministic testing
        var random = new Random(123);

        for (int trial = 0; trial < 100; trial++)
        {
            var tracker = new ReRunRetryTracker(totalRacers: 20, random);
            tracker.EnqueueForReRun(new Bib("5"), positionWhenInterrupted: 4);

            // Assert - position should be at least 2 positions later
            var scheduled = tracker.PendingReRunStarts[0];
            scheduled.ScheduledAfterPosition.Should().BeGreaterThanOrEqualTo(6,
                $"trial {trial}: re-run should be at least 2 positions later");
        }
    }

    [Fact]
    public void GetScheduledReRunStart_ReturnsNullWhenNoMatchingPosition()
    {
        // Arrange
        var tracker = new ReRunRetryTracker(totalRacers: 20);
        // Don't enqueue anything

        // Act
        var result = tracker.GetScheduledReRunStart(currentPosition: 5, remainingRacers: 14);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void GetScheduledReRunStart_ReturnsBibAtScheduledPosition()
    {
        // Arrange - use fixed random for predictability
        var random = new Random(123);
        var tracker = new ReRunRetryTracker(totalRacers: 30, random);
        tracker.EnqueueForReRun(new Bib("5"), positionWhenInterrupted: 4);

        // Get the scheduled position to verify it was set
        tracker.PendingReRunStarts.Should().HaveCount(1);
        var scheduledPosition = tracker.PendingReRunStarts[0].ScheduledAfterPosition;

        // Act - directly get at the scheduled position
        // Need remainingRacers > 1 for it to return
        var remainingRacers = 30 - scheduledPosition - 1;
        var result = tracker.GetScheduledReRunStart(scheduledPosition, remainingRacers);

        // Assert - if remainingRacers was <= 1, result would be null (safety check)
        if (remainingRacers > 1)
        {
            result.Should().NotBeNull("bib should be returned at its scheduled position");
            result!.Value.Value.Should().Be("5");
            tracker.PendingReRunStarts.Should().BeEmpty();
        }
        else
        {
            result.Should().BeNull("should not return bib when too close to end");
            tracker.PendingReRunStarts.Should().HaveCount(1);
        }
    }

    [Fact]
    public void GetScheduledReRunStart_ReturnsNullWhenRemainingRacersIsOne()
    {
        // Arrange - force scheduling at a position
        var random = new Random(42);
        var tracker = new ReRunRetryTracker(totalRacers: 20, random);
        tracker.EnqueueForReRun(new Bib("5"), positionWhenInterrupted: 4);

        // Act - pretend we're at second-to-last position with only 1 remaining
        var result = tracker.GetScheduledReRunStart(currentPosition: 18, remainingRacers: 1);

        // Assert - should return null even if something is scheduled
        // because we can't have provisional re-run as last racer
        result.Should().BeNull();
    }

    [Fact]
    public void MultipleEnqueues_SortedByScheduledPosition()
    {
        // Arrange - use fixed random
        var random = new Random(999);
        var tracker = new ReRunRetryTracker(totalRacers: 30, random);

        // Act - enqueue multiple bibs
        tracker.EnqueueForReRun(new Bib("3"), positionWhenInterrupted: 2);
        tracker.EnqueueForReRun(new Bib("7"), positionWhenInterrupted: 6);
        tracker.EnqueueForReRun(new Bib("5"), positionWhenInterrupted: 4);

        // Assert - should be sorted by scheduled position
        var positions = tracker.PendingReRunStarts
            .Select(p => p.ScheduledAfterPosition)
            .ToList();

        positions.Should().BeInAscendingOrder();
    }

    [Fact]
    public void EnqueueForReRun_NearEndOfRace_StillSchedulesValidPosition()
    {
        // Arrange - re-run near end of race
        var tracker = new ReRunRetryTracker(totalRacers: 20);

        // Act - re-run at position 15 (5 racers left)
        tracker.EnqueueForReRun(new Bib("16"), positionWhenInterrupted: 15);

        // Assert - should still schedule somewhere valid
        tracker.PendingReRunStarts.Should().HaveCount(1);
        var scheduled = tracker.PendingReRunStarts[0];
        scheduled.ScheduledAfterPosition.Should().BeLessThan(19);
    }

    [Fact]
    public void GetScheduledReRunStart_ReturnsNullWhenRemainingRacersIsZero()
    {
        // Arrange
        var tracker = new ReRunRetryTracker(totalRacers: 20);
        tracker.EnqueueForReRun(new Bib("5"), positionWhenInterrupted: 4);

        // Act - at last position
        var result = tracker.GetScheduledReRunStart(currentPosition: 19, remainingRacers: 0);

        // Assert
        result.Should().BeNull();
    }
}
