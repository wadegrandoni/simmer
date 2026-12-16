using FluentAssertions;
using Simmer.Core.Evaluation;
using Simmer.Core.NatFIS.Models;
using Simmer.Core.Scenarios;
using Simmer.Core.Scenarios.FinishPlans;
using Simmer.Core.Scenarios.StartPlans;
using Simmer.Core.Simulation;
using Simmer.Core.Tests.Fakes;
using Xunit;

namespace Simmer.Core.Tests.Scenarios;

public sealed class ReRunIntegrationTests
{
    [Fact]
    public void ScenarioStartPlanProvider_ForProvisionalReRunBib_ReturnsProvisionalReRunStartPlan()
    {
        // Arrange
        var config = new StartScenarioConfiguration
        {
            DnsPercentage = 0,
            ResendDnsLater = false
        };

        var allRacers = Enumerable.Range(1, 10).Select(i => new Bib(i.ToString())).ToList();
        var ctx = CreateTestContext();
        var provider = new ScenarioStartPlanProvider(ctx, config, allRacers);

        // Mark a bib as provisional re-run (simulating what ReRunFinishPlan does)
        provider.MarkAsProvisionalReRun(new Bib("5"));
        var skier = new SkierState { Bib = new Bib("5"), Status = SkierStatus.InGate };

        // Act
        var plan = provider.GetPlanFor(skier);

        // Assert
        plan.Should().BeOfType<ProvisionalReRunStartPlan>();
    }

    [Fact]
    public async Task FullFlow_ReRunRacerGetsScheduledAndExecutesProvisionally()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var hooks = new FakeRaceSimulatorHooks();
        var parrot = new FakeParrotOrchestrator();

        var config = new StartScenarioConfiguration
        {
            DnsPercentage = 0,
            ResendDnsLater = false
        };

        // Small race for simplicity
        var allRacers = Enumerable.Range(1, 10).Select(i => new Bib(i.ToString())).ToList();
        var reRunTracker = new ReRunRetryTracker(10);
        var ctx = CreateTestContext(hooks, prompts, parrot);
        var provider = new ScenarioStartPlanProvider(ctx, config, allRacers);

        // Create a ReRunFinishPlan for bib 3
        var reRunPlan = new ReRunFinishPlan(
            ctx,
            new Bib("3"),
            reRunTracker,
            provider.MarkAsProvisionalReRun,
            originalPosition: 2);

        var skier = new SkierState { Bib = new Bib("3"), Status = SkierStatus.OnCourse };

        // Act - execute re-run finish plan
        await reRunPlan.ExecuteAsync(
            skier,
            plannedRunTime: TimeSpan.FromSeconds(60),
            bibsOnCourse: new List<Bib> { new Bib("3") },
            CancellationToken.None);

        // Assert - should be scheduled for provisional re-run
        reRunTracker.PendingReRunStarts.Should().HaveCount(1);
        provider.IsProvisionalReRun(skier.Bib).Should().BeTrue();

        // Clear prompts for next phase
        prompts.Clear();

        // Act - now get plan for same bib (should be provisional re-run)
        skier.Status = SkierStatus.InGate;
        var provisionalPlan = provider.GetPlanFor(skier);
        provisionalPlan.Should().BeOfType<ProvisionalReRunStartPlan>();

        // Execute provisional re-run start
        var result = await provisionalPlan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert
        result.Should().BeTrue("provisional re-run start should succeed");
        prompts.Prompts.Should().Contain(p => p.Persona == "Jury" && p.Text.ToLower().Contains("provisional"));
        prompts.Prompts.Should().Contain(p => p.Persona == "Starter" && p.Text.Contains("in the gate"));
    }

    [Fact]
    public void ReRunRetryTracker_ProvisionalNeverScheduledAsLastRacer()
    {
        // Arrange & Act - run many trials to ensure safety constraint
        var random = new Random(12345);

        for (int trial = 0; trial < 100; trial++)
        {
            var tracker = new ReRunRetryTracker(totalRacers: 10, random);

            // Re-run multiple racers at different positions
            tracker.EnqueueForReRun(new Bib("2"), positionWhenInterrupted: 1);
            tracker.EnqueueForReRun(new Bib("4"), positionWhenInterrupted: 3);
            tracker.EnqueueForReRun(new Bib("6"), positionWhenInterrupted: 5);

            // Assert - none should be at position 9 (last)
            foreach (var pending in tracker.PendingReRunStarts)
            {
                pending.ScheduledAfterPosition.Should().BeLessThan(9,
                    $"trial {trial}: provisional re-run should never be scheduled as last racer");
            }
        }
    }

    [Fact]
    public void StatusVerifier_HandlesReRunStatus_WhenRacerFinished()
    {
        // Arrange
        var verifier = new StatusVerifier();
        var race = CreateRaceWithCompetitor("5", status: 1); // 1 = Finished
        var expected = new Dictionary<string, ExpectedRaceStatus>
        {
            ["5"] = ExpectedRaceStatus.ReRun
        };

        // Act
        var result = verifier.VerifyStatuses(expected, race);

        // Assert - re-run racer who finished should pass verification
        result.AllPassed.Should().BeTrue("re-run racer who finished should pass");
        result.Passed.Should().Be(1);
        result.Failed.Should().Be(0);
    }

    [Fact]
    public void StatusVerifier_HandlesReRunStatus_WhenRacerStillDnf()
    {
        // Arrange
        var verifier = new StatusVerifier();
        var race = CreateRaceWithCompetitor("5", status: 2); // 2 = DNF
        var expected = new Dictionary<string, ExpectedRaceStatus>
        {
            ["5"] = ExpectedRaceStatus.ReRun
        };

        // Act
        var result = verifier.VerifyStatuses(expected, race);

        // Assert - re-run racer still marked as DNF should fail verification
        result.AllPassed.Should().BeFalse("re-run racer still DNF should fail");
        result.Passed.Should().Be(0);
        result.Failed.Should().Be(1);
        result.Results[0].Error.Should().Contain("Expected ReRun, got DNF");
    }

    [Fact]
    public async Task ReRunFinishPlan_CorrectlyRemovesFromCourse()
    {
        // Arrange
        var hooks = new FakeRaceSimulatorHooks();
        var prompts = new FakePromptPlayer();
        var tracker = new ReRunRetryTracker(20);
        var provisionalReRunBibs = new HashSet<string>();

        var ctx = CreateTestContext(hooks, prompts);
        var plan = new ReRunFinishPlan(
            ctx,
            new Bib("5"),
            tracker,
            bib => provisionalReRunBibs.Add(bib.Value),
            originalPosition: 4);

        var skier = new SkierState { Bib = new Bib("5"), Status = SkierStatus.OnCourse };

        // Act
        await plan.ExecuteAsync(
            skier,
            plannedRunTime: TimeSpan.FromSeconds(60),
            bibsOnCourse: new List<Bib> { new Bib("5") },
            CancellationToken.None);

        // Assert
        hooks.RemovedFromCourse.Should().Contain(bib => bib.Value == "5");
        hooks.RacerCompletedSignals.Should().Be(1);
    }

    [Fact]
    public async Task AllAnnouncementsPlayInCorrectOrder()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(new FakeRaceSimulatorHooks(), prompts, new FakeParrotOrchestrator());
        var plan = new ProvisionalReRunStartPlan(ctx, new Bib("11"));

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

        // 1. Starter announces in gate
        prompts.Prompts[0].Persona.Should().Be("Starter");
        prompts.Prompts[0].Text.Should().Contain("in the gate");
        prompts.Prompts[0].HasExpectedResponse.Should().BeTrue("starter expects response");

        // 2. Jury announces provisional re-run
        prompts.Prompts[1].Persona.Should().Be("Jury");
        prompts.Prompts[1].Text.ToLower().Should().Contain("provisional");
        prompts.Prompts[1].HasExpectedResponse.Should().BeTrue("jury needs confirmation");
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

    private static Race CreateRaceWithCompetitor(string bib, int status, long microFinish = 60000000)
    {
        return new Race
        {
            CurrentSex = "M",
            Competitors = new List<Competitor>
            {
                new Competitor
                {
                    Bib = bib,
                    Time1 = new TimeRecord
                    {
                        Status = status,
                        MicroFinish = status == 1 ? microFinish : 0 // Only set finish time if finished
                    }
                }
            }
        };
    }
}
