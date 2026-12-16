using FluentAssertions;
using Simmer.Core.Scenarios;
using Simmer.Core.Scenarios.StartPlans;
using Simmer.Core.Simulation;
using Simmer.Core.Tests.Fakes;
using Xunit;

namespace Simmer.Core.Tests.Scenarios;

public sealed class DnsWithRetryStartPlanTests
{
    [Fact]
    public async Task ExecuteAsync_EnqueuesForRetryAndSignalsCompleted()
    {
        // Arrange
        var hooks = new FakeRaceSimulatorHooks();
        var prompts = new FakePromptPlayer();
        var tracker = new DnsRetryTracker(20);
        var provisionalBibs = new HashSet<string>();

        var ctx = CreateTestContext(hooks, prompts);
        var plan = new DnsWithRetryStartPlan(
            ctx,
            new Bib("5"),
            tracker,
            bib => provisionalBibs.Add(bib.Value),
            currentPosition: 4);

        var skier = new SkierState { Bib = new Bib("5"), Status = SkierStatus.InGate };

        // Act
        var result = await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert
        result.Should().BeFalse("DNS plan should return false");
        tracker.PendingProvisionalStarts.Should().HaveCount(1, "should enqueue for retry");
        provisionalBibs.Should().Contain("5", "should mark as provisional");
        hooks.RacerCompletedSignals.Should().Be(1, "should signal completion");
    }

    [Fact]
    public async Task ExecuteAsync_PlaysStarterMissingAnnouncement()
    {
        // Arrange
        var hooks = new FakeRaceSimulatorHooks();
        var prompts = new FakePromptPlayer();
        var tracker = new DnsRetryTracker(20);
        var provisionalBibs = new HashSet<string>();

        var ctx = CreateTestContext(hooks, prompts);
        var plan = new DnsWithRetryStartPlan(
            ctx,
            new Bib("5"),
            tracker,
            bib => provisionalBibs.Add(bib.Value),
            currentPosition: 4);

        var skier = new SkierState { Bib = new Bib("5"), Status = SkierStatus.InGate };
        var bibsOnCourse = new List<Bib> { new Bib("4") }; // Previous racer on course

        // Act
        await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse,
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert
        prompts.Prompts.Should().Contain(p =>
            p.Persona == "Starter" && p.Text.Contains("missing"),
            "should announce missing racer");
    }

    [Fact]
    public async Task ExecuteAsync_PlaysJuryDnsWithProvisionalLaterAnnouncement()
    {
        // Arrange
        var hooks = new FakeRaceSimulatorHooks();
        var prompts = new FakePromptPlayer();
        var tracker = new DnsRetryTracker(20);
        var provisionalBibs = new HashSet<string>();

        var ctx = CreateTestContext(hooks, prompts);
        var plan = new DnsWithRetryStartPlan(
            ctx,
            new Bib("5"),
            tracker,
            bib => provisionalBibs.Add(bib.Value),
            currentPosition: 4);

        var skier = new SkierState { Bib = new Bib("5"), Status = SkierStatus.InGate };

        // Act
        await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert - jury announcement mentions "later" or "provisional"
        prompts.Prompts.Should().Contain(p =>
            p.Persona == "Jury" && (p.Text.Contains("later") || p.Text.Contains("provisional")),
            "should announce will start provisionally later");
    }

    [Fact]
    public async Task ExecuteAsync_DoesNotMarkStatusAsDns()
    {
        // Arrange
        var hooks = new FakeRaceSimulatorHooks();
        var prompts = new FakePromptPlayer();
        var tracker = new DnsRetryTracker(20);
        var provisionalBibs = new HashSet<string>();

        var ctx = CreateTestContext(hooks, prompts);
        var plan = new DnsWithRetryStartPlan(
            ctx,
            new Bib("5"),
            tracker,
            bib => provisionalBibs.Add(bib.Value),
            currentPosition: 4);

        var skier = new SkierState { Bib = new Bib("5"), Status = SkierStatus.InGate };

        // Act
        await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert - status should NOT be DNS (will start provisionally later)
        skier.Status.Should().NotBe(SkierStatus.DNS,
            "status should not be DNS since they'll start provisionally");
    }

    [Fact]
    public async Task ExecuteAsync_ForNonTargetBib_ExecutesStartSequence()
    {
        // Arrange
        var hooks = new FakeRaceSimulatorHooks();
        var prompts = new FakePromptPlayer();
        var tracker = new DnsRetryTracker(20);
        var provisionalBibs = new HashSet<string>();
        var startSequenceCalled = false;

        var ctx = CreateTestContext(hooks, prompts);
        var plan = new DnsWithRetryStartPlan(
            ctx,
            new Bib("5"),
            tracker,
            bib => provisionalBibs.Add(bib.Value),
            currentPosition: 4);

        // Different bib than target
        var skier = new SkierState { Bib = new Bib("7"), Status = SkierStatus.InGate };

        // Act
        var result = await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => { startSequenceCalled = true; return Task.CompletedTask; },
            CancellationToken.None);

        // Assert
        result.Should().BeTrue("non-target bib should start normally");
        startSequenceCalled.Should().BeTrue("start sequence should be called");
    }

    [Fact]
    public void WillStart_ReturnsFalse()
    {
        // Arrange
        var ctx = CreateTestContext(new FakeRaceSimulatorHooks(), new FakePromptPlayer());
        var plan = new DnsWithRetryStartPlan(
            ctx,
            new Bib("5"),
            new DnsRetryTracker(20),
            _ => { },
            currentPosition: 4);

        // Assert
        plan.WillStart.Should().BeFalse();
    }

    [Fact]
    public void ExpectedStatusIfNoStart_ReturnsNotStarted()
    {
        // Arrange
        var ctx = CreateTestContext(new FakeRaceSimulatorHooks(), new FakePromptPlayer());
        var plan = new DnsWithRetryStartPlan(
            ctx,
            new Bib("5"),
            new DnsRetryTracker(20),
            _ => { },
            currentPosition: 4);

        // Assert - not DNS because they'll start provisionally
        plan.ExpectedStatusIfNoStart.Should().Be(SkierStatus.NotStarted);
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
