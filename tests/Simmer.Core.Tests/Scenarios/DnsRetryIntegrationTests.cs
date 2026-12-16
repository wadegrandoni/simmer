using FluentAssertions;
using Simmer.Core.Scenarios;
using Simmer.Core.Scenarios.StartPlans;
using Simmer.Core.Simulation;
using Simmer.Core.Tests.Fakes;
using Xunit;

namespace Simmer.Core.Tests.Scenarios;

public sealed class DnsRetryIntegrationTests
{
    [Fact]
    public void ScenarioStartPlanProvider_WithResendDnsLater_ExcludesLastRacerFromDns()
    {
        // Arrange
        var config = new StartScenarioConfiguration
        {
            DnsPercentage = 100, // 100% to make all eligible racers DNS
            ResendDnsLater = true
        };

        var allRacers = Enumerable.Range(1, 10).Select(i => new Bib(i.ToString())).ToList();
        var tracker = new DnsRetryTracker(10);
        var ctx = CreateTestContext();

        // Act
        var provider = new ScenarioStartPlanProvider(ctx, config, allRacers, tracker);

        // Assert - last racer (bib 10) should NOT be in DNS list
        config.DnsBibs.Should().NotContain("10", "last racer should be excluded from DNS");
    }

    [Fact]
    public void ScenarioStartPlanProvider_WithResendDnsLater_ReturnsDnsWithRetryPlan()
    {
        // Arrange
        var config = new StartScenarioConfiguration
        {
            DnsPercentage = 100,
            ResendDnsLater = true
        };

        var allRacers = Enumerable.Range(1, 10).Select(i => new Bib(i.ToString())).ToList();
        var tracker = new DnsRetryTracker(10);
        var ctx = CreateTestContext();
        var provider = new ScenarioStartPlanProvider(ctx, config, allRacers, tracker);

        // Get a DNS bib (not last one)
        var dnsBib = config.DnsBibs.First();
        var skier = new SkierState { Bib = new Bib(dnsBib), Status = SkierStatus.InGate };

        // Act
        var plan = provider.GetPlanFor(skier);

        // Assert
        plan.Should().BeOfType<DnsWithRetryStartPlan>();
    }

    [Fact]
    public void ScenarioStartPlanProvider_WithoutResendDnsLater_ReturnsRegularDnsPlan()
    {
        // Arrange
        var config = new StartScenarioConfiguration
        {
            DnsPercentage = 100,
            ResendDnsLater = false // Disabled
        };

        var allRacers = Enumerable.Range(1, 10).Select(i => new Bib(i.ToString())).ToList();
        var ctx = CreateTestContext();
        var provider = new ScenarioStartPlanProvider(ctx, config, allRacers);

        // Get a DNS bib
        var dnsBib = config.DnsBibs.First();
        var skier = new SkierState { Bib = new Bib(dnsBib), Status = SkierStatus.InGate };

        // Act
        var plan = provider.GetPlanFor(skier);

        // Assert
        plan.Should().BeOfType<DnsStartPlan>();
    }

    [Fact]
    public void ScenarioStartPlanProvider_ForProvisionalBib_ReturnsProvisionalStartPlan()
    {
        // Arrange
        var config = new StartScenarioConfiguration
        {
            DnsPercentage = 50,
            ResendDnsLater = true
        };

        var allRacers = Enumerable.Range(1, 10).Select(i => new Bib(i.ToString())).ToList();
        var tracker = new DnsRetryTracker(10);
        var ctx = CreateTestContext();
        var provider = new ScenarioStartPlanProvider(ctx, config, allRacers, tracker);

        // Mark a bib as provisional (simulating what DnsWithRetryStartPlan does)
        provider.MarkAsProvisional(new Bib("5"));
        var skier = new SkierState { Bib = new Bib("5"), Status = SkierStatus.InGate };

        // Act
        var plan = provider.GetPlanFor(skier);

        // Assert
        plan.Should().BeOfType<ProvisionalDnsStartPlan>();
    }

    [Fact]
    public async Task FullFlow_DnsRacerGetsScheduledAndExecutesProvisionally()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var hooks = new FakeRaceSimulatorHooks();
        var parrot = new FakeParrotOrchestrator();

        var config = new StartScenarioConfiguration
        {
            DnsPercentage = 100,
            ResendDnsLater = true
        };

        // Small race for simplicity
        var allRacers = Enumerable.Range(1, 5).Select(i => new Bib(i.ToString())).ToList();
        var tracker = new DnsRetryTracker(5);
        var ctx = CreateTestContext(hooks, prompts, parrot);
        var provider = new ScenarioStartPlanProvider(ctx, config, allRacers, tracker);

        // Get the first DNS bib
        var dnsBib = config.DnsBibs.First();
        var skier = new SkierState { Bib = new Bib(dnsBib), Status = SkierStatus.InGate };

        // Act - execute DNS with retry
        var dnsPlan = provider.GetPlanFor(skier);
        await dnsPlan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert - should be scheduled for provisional
        tracker.PendingProvisionalStarts.Should().HaveCount(1);
        provider.IsProvisional(skier.Bib).Should().BeTrue();

        // Clear prompts for next phase
        prompts.Clear();

        // Act - now get plan for same bib (should be provisional)
        var provisionalPlan = provider.GetPlanFor(skier);
        provisionalPlan.Should().BeOfType<ProvisionalDnsStartPlan>();

        // Execute provisional start
        var result = await provisionalPlan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert
        result.Should().BeTrue("provisional start should succeed");
        prompts.Prompts.Should().Contain(p => p.Persona == "Jury" && p.Text.Contains("provisional"));
        prompts.Prompts.Should().Contain(p => p.Persona == "Starter" && p.Text.Contains("in the gate"));
    }

    [Fact]
    public void DnsRetryTracker_ProvisionalNeverScheduledAsLastRacer()
    {
        // Arrange & Act - run many trials to ensure safety constraint
        var random = new Random(12345);

        for (int trial = 0; trial < 100; trial++)
        {
            var tracker = new DnsRetryTracker(totalRacers: 10, random);

            // DNS multiple racers at different positions
            tracker.EnqueueForRetry(new Bib("2"), originalPosition: 1);
            tracker.EnqueueForRetry(new Bib("4"), originalPosition: 3);
            tracker.EnqueueForRetry(new Bib("6"), originalPosition: 5);

            // Assert - none should be at position 9 (last)
            foreach (var pending in tracker.PendingProvisionalStarts)
            {
                pending.ScheduledAfterPosition.Should().BeLessThan(9,
                    $"trial {trial}: provisional should never be scheduled as last racer");
            }
        }
    }

    [Fact]
    public void ProvisionalStartScheduling_WithForerunners_PositionSystemIsConsistent()
    {
        // This test verifies that when forerunners are present, the position system
        // used by ScenarioStartPlanProvider and DnsRetryTracker is consistent.
        // The key insight: positions should be tracked in NON-FORERUNNER space.

        // Arrange - Include forerunners (F1, F2) and racers (1-8)
        var allRacers = new List<Bib>
        {
            new Bib("F1"), new Bib("F2"),  // 2 forerunners
            new Bib("1"), new Bib("2"), new Bib("3"), new Bib("4"),
            new Bib("5"), new Bib("6"), new Bib("7"), new Bib("8")
        };

        var config = new StartScenarioConfiguration
        {
            DnsPercentage = 0,
            ResendDnsLater = true
        };
        config.DnsBibs.Add("2");  // Bib 2 will DNS

        var nonForerunnerCount = allRacers.Count(b => !b.IsForerunner);  // 8
        var tracker = new DnsRetryTracker(nonForerunnerCount, new Random(42));
        var ctx = CreateTestContext();
        var provider = new ScenarioStartPlanProvider(ctx, config, allRacers, tracker);

        // Execute DNS plan to enqueue for retry
        var skier = new SkierState { Bib = new Bib("2"), Status = SkierStatus.InGate };
        var plan = provider.GetPlanFor(skier);
        _ = plan.ExecuteAsync(skier, null, new List<Bib>(), () => Task.CompletedTask, CancellationToken.None).Result;

        // Verify the provisional was scheduled
        tracker.PendingProvisionalStarts.Should().HaveCount(1);
        var scheduledPos = tracker.PendingProvisionalStarts[0].ScheduledAfterPosition;

        // CORRECT BEHAVIOR: Iterate with NON-FORERUNNER positions only
        // This is what the fixed RaceSimulator does
        Bib? foundBib = null;
        int foundAtPosition = -1;
        for (int nonForerunnerPos = 0; nonForerunnerPos < nonForerunnerCount; nonForerunnerPos++)
        {
            var remaining = nonForerunnerCount - nonForerunnerPos - 1;
            var result = tracker.GetScheduledProvisionalStart(nonForerunnerPos, remaining);
            if (result != null)
            {
                foundBib = result;
                foundAtPosition = nonForerunnerPos;
                break;
            }
        }

        foundBib.Should().NotBeNull(
            "provisional should be found when iterating by non-forerunner position");
        foundBib!.Value.Value.Should().Be("2");
        foundAtPosition.Should().Be(scheduledPos,
            "provisional should be found at the scheduled position");
    }

    [Fact]
    public void ProvisionalStartScheduling_PositionMismatchWouldCauseMiss()
    {
        // This test demonstrates WHY position alignment matters.
        // If we query with the WRONG position (offset by forerunners), we miss the provisional.

        // Arrange
        var nonForerunnerCount = 8;
        var forerunnerCount = 2;
        var tracker = new DnsRetryTracker(nonForerunnerCount, new Random(42));

        // Manually enqueue a provisional at non-forerunner position 4
        tracker.EnqueueForRetry(new Bib("2"), originalPosition: 1);
        var scheduledPos = tracker.PendingProvisionalStarts[0].ScheduledAfterPosition;

        // WRONG: Query with position offset by forerunners (simulating old bug)
        // If we add forerunnerCount to the position, we'll never find the scheduled position
        var wrongPosition = scheduledPos + forerunnerCount;  // e.g., 4 + 2 = 6
        var remaining = nonForerunnerCount - wrongPosition;  // Would be negative or too small
        if (remaining > 1 && wrongPosition < nonForerunnerCount)
        {
            var wrongResult = tracker.GetScheduledProvisionalStart(wrongPosition, remaining);
            wrongResult.Should().BeNull("querying with wrong position should not find the provisional");
        }

        // CORRECT: Query with the actual scheduled position
        var correctRemaining = nonForerunnerCount - scheduledPos - 1;
        var correctResult = tracker.GetScheduledProvisionalStart(scheduledPos, correctRemaining);
        correctResult.Should().NotBeNull("querying with correct position should find the provisional");
    }

    [Fact]
    public async Task AllAnnouncementsPlayInCorrectOrder()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(new FakeRaceSimulatorHooks(), prompts, new FakeParrotOrchestrator());
        var plan = new ProvisionalDnsStartPlan(ctx, new Bib("11"));

        var skier = new SkierState { Bib = new Bib("11"), Status = SkierStatus.InGate };
        var nextSkier = new SkierState { Bib = new Bib("18"), Status = SkierStatus.NotStarted };

        // Act
        await plan.ExecuteAsync(
            skier,
            nextSkier,
            bibsOnCourse: new List<Bib> { new Bib("17") },
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert - verify exact sequence
        prompts.Prompts.Should().HaveCountGreaterThanOrEqualTo(2);

        // 1. Jury announces provisional start
        prompts.Prompts[0].Persona.Should().Be("Jury");
        prompts.Prompts[0].Text.Should().Contain("provisional");
        prompts.Prompts[0].HasExpectedResponse.Should().BeTrue("jury needs confirmation");

        // 2. Starter announces in gate
        prompts.Prompts[1].Persona.Should().Be("Starter");
        prompts.Prompts[1].Text.Should().Contain("in the gate");
        prompts.Prompts[1].HasExpectedResponse.Should().BeTrue("starter expects response");
    }

    private static ScenarioContext CreateTestContext(
        FakeRaceSimulatorHooks? hooks = null,
        FakePromptPlayer? prompts = null,
        FakeParrotOrchestrator? parrot = null)
    {
        return new ScenarioContext
        {
            Parrot = parrot ?? new FakeParrotOrchestrator(),
            Prompts = prompts ?? new FakePromptPlayer(),
            Log = new SimulationLog(),
            SimulatorHooks = hooks ?? new FakeRaceSimulatorHooks(),
            CancellationToken = CancellationToken.None,
            TargetBib = new Bib("1")
        };
    }
}
