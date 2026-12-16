using FluentAssertions;
using Simmer.Core.Scenarios;
using Simmer.Core.Scenarios.FinishPlans;
using Simmer.Core.Simulation;
using Simmer.Core.Tests.Fakes;
using Xunit;

namespace Simmer.Core.Tests.Scenarios;

public sealed class ReRunFinishPlanTests
{
    [Fact]
    public async Task ExecuteAsync_EnqueuesRacerForReRun()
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
        tracker.PendingReRunStarts.Should().HaveCount(1, "should enqueue for re-run");
        provisionalReRunBibs.Should().Contain("5", "should mark as provisional re-run");
    }

    [Fact]
    public async Task ExecuteAsync_MarksReRunPending()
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

        // Assert - should use MarkReRunPendingAsync (not MarkDnfAsync) to avoid appearing in DNF list
        hooks.ReRunPendingMarkings.Should().HaveCount(1, "should mark as re-run pending");
        hooks.ReRunPendingMarkings[0].Bib.Value.Should().Be("5");
        hooks.DnfMarkings.Should().BeEmpty("should not add to DNF list");
        skier.Status.Should().Be(SkierStatus.DNF);
    }

    [Fact]
    public async Task ExecuteAsync_LogsExpectedStatusAsReRun()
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
        var expectedStatus = ctx.Log.GetExpectedStatus("5");
        expectedStatus.Should().Be(ExpectedRaceStatus.ReRun, "should log expected status as ReRun");
    }

    [Fact]
    public async Task ExecuteAsync_PlaysJuryAnnouncement()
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
        prompts.Prompts.Should().Contain(p =>
            p.Persona == "Jury" && (p.Text.Contains("re-run") || p.Text.Contains("Re-Run")),
            "should play jury announcement about re-run");
    }

    [Fact]
    public async Task ExecuteAsync_OnlyExecutesForTargetBib()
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

        // Different bib than target
        var skier = new SkierState { Bib = new Bib("7"), Status = SkierStatus.OnCourse };

        // Act
        await plan.ExecuteAsync(
            skier,
            plannedRunTime: TimeSpan.FromSeconds(60),
            bibsOnCourse: new List<Bib> { new Bib("7") },
            CancellationToken.None);

        // Assert - nothing should happen for non-target bib
        tracker.PendingReRunStarts.Should().BeEmpty("should not enqueue non-target bib");
        provisionalReRunBibs.Should().BeEmpty("should not mark non-target as provisional");
        hooks.ReRunPendingMarkings.Should().BeEmpty("should not mark re-run pending for non-target");
    }

    [Fact]
    public void WillRecordFinish_ReturnsFalse()
    {
        // Arrange
        var ctx = CreateTestContext(new FakeRaceSimulatorHooks(), new FakePromptPlayer());
        var plan = new ReRunFinishPlan(
            ctx,
            new Bib("5"),
            new ReRunRetryTracker(20),
            _ => { },
            originalPosition: 4);

        // Assert
        plan.WillRecordFinish.Should().BeFalse();
    }

    [Fact]
    public void ExpectedStatus_ReturnsDnf()
    {
        // Arrange
        var ctx = CreateTestContext(new FakeRaceSimulatorHooks(), new FakePromptPlayer());
        var plan = new ReRunFinishPlan(
            ctx,
            new Bib("5"),
            new ReRunRetryTracker(20),
            _ => { },
            originalPosition: 4);

        // Assert - ExpectedStatus is DNF because the re-run plan marks them DNF initially
        plan.ExpectedStatus.Should().Be(SkierStatus.DNF);
    }

    [Fact]
    public async Task ExecuteAsync_RemovesFromCourseAndSignalsCompleted()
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
        hooks.RemovedFromCourse.Should().Contain(bib => bib.Value == "5", "should remove from course");
        hooks.RacerCompletedSignals.Should().Be(1, "should signal completion");
    }

    private static ScenarioContext CreateTestContext(
        FakeRaceSimulatorHooks hooks,
        FakePromptPlayer prompts)
    {
        return new ScenarioContext
        {
            Parrot = new FakeParrotOrchestrator(),
            Prompts = prompts,
            Log = new SimulationLog(),
            SimulatorHooks = hooks,
            CancellationToken = CancellationToken.None,
            TargetBib = new Bib("5")
        };
    }
}
