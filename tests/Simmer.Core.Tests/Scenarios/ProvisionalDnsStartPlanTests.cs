using FluentAssertions;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Scenarios;
using Simmer.Core.Scenarios.StartPlans;
using Simmer.Core.Simulation;
using Simmer.Core.Tests.Fakes;
using Xunit;

namespace Simmer.Core.Tests.Scenarios;

public sealed class ProvisionalDnsStartPlanTests
{
    [Fact]
    public async Task ExecuteAsync_PlaysJuryProvisionalAnnouncement()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(prompts);
        var plan = new ProvisionalDnsStartPlan(ctx, new Bib("11"));

        var skier = new SkierState { Bib = new Bib("11"), Status = SkierStatus.InGate };
        var nextSkier = new SkierState { Bib = new Bib("18"), Status = SkierStatus.NotStarted };

        // Act
        await plan.ExecuteAsync(
            skier,
            nextSkier,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert
        prompts.Prompts.Should().Contain(p =>
            p.Persona == "Jury" && p.Text.Contains("provisional"),
            "should announce provisional start");
    }

    [Fact]
    public async Task ExecuteAsync_ExpectsProvisionalStartConfirmParrotType()
    {
        // Arrange
        var parrot = new FakeParrotOrchestrator();
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(prompts, parrot);
        var plan = new ProvisionalDnsStartPlan(ctx, new Bib("11"));

        var skier = new SkierState { Bib = new Bib("11"), Status = SkierStatus.InGate };

        // Act
        await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert - first prompt should have expected call for provisional confirm
        prompts.Prompts.Should().Contain(p =>
            p.Persona == "Jury" && p.HasExpectedResponse,
            "jury announcement should expect a response");
    }

    [Fact]
    public async Task ExecuteAsync_PlaysStarterInGateAnnouncement()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(prompts);
        var plan = new ProvisionalDnsStartPlan(ctx, new Bib("11"));

        var skier = new SkierState { Bib = new Bib("11"), Status = SkierStatus.InGate };

        // Act
        await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert
        prompts.Prompts.Should().Contain(p =>
            p.Persona == "Starter" && p.Text.Contains("in the gate"),
            "should announce racer in the gate");
    }

    [Fact]
    public async Task ExecuteAsync_CallsStartSequence()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(prompts);
        var plan = new ProvisionalDnsStartPlan(ctx, new Bib("11"));
        var startSequenceCalled = false;

        var skier = new SkierState { Bib = new Bib("11"), Status = SkierStatus.InGate };

        // Act
        await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => { startSequenceCalled = true; return Task.CompletedTask; },
            CancellationToken.None);

        // Assert
        startSequenceCalled.Should().BeTrue("should call start sequence after announcements");
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsTrue()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(prompts);
        var plan = new ProvisionalDnsStartPlan(ctx, new Bib("11"));

        var skier = new SkierState { Bib = new Bib("11"), Status = SkierStatus.InGate };

        // Act
        var result = await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert
        result.Should().BeTrue("provisional start should actually start the racer");
    }

    [Fact]
    public void WillStart_ReturnsTrue()
    {
        // Arrange
        var ctx = CreateTestContext(new FakePromptPlayer());
        var plan = new ProvisionalDnsStartPlan(ctx, new Bib("11"));

        // Assert
        plan.WillStart.Should().BeTrue();
    }

    [Fact]
    public void ExpectedStatusIfNoStart_ReturnsNotStarted()
    {
        // Arrange
        var ctx = CreateTestContext(new FakePromptPlayer());
        var plan = new ProvisionalDnsStartPlan(ctx, new Bib("11"));

        // Assert
        plan.ExpectedStatusIfNoStart.Should().Be(SkierStatus.NotStarted);
    }

    [Fact]
    public async Task ExecuteAsync_AnnouncementSequenceIsCorrect()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(prompts);
        var plan = new ProvisionalDnsStartPlan(ctx, new Bib("11"));

        var skier = new SkierState { Bib = new Bib("11"), Status = SkierStatus.InGate };

        // Act
        await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert - should have at least 2 prompts: Jury and Starter
        prompts.Prompts.Should().HaveCountGreaterThanOrEqualTo(2);

        // First prompt should be Jury
        prompts.Prompts[0].Persona.Should().Be("Jury");

        // Second prompt should be Starter
        prompts.Prompts[1].Persona.Should().Be("Starter");
    }

    private static ScenarioContext CreateTestContext(
        FakePromptPlayer prompts,
        FakeParrotOrchestrator? parrot = null)
    {
        return new ScenarioContext
        {
            Parrot = parrot ?? new FakeParrotOrchestrator(),
            Prompts = prompts,
            Log = new SimulationLog(),
            SimulatorHooks = new FakeRaceSimulatorHooks(),
            CancellationToken = CancellationToken.None,
            TargetBib = new Bib("11")
        };
    }
}
