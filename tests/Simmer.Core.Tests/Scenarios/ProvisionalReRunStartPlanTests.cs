using FluentAssertions;
using Simmer.Core.Scenarios;
using Simmer.Core.Scenarios.StartPlans;
using Simmer.Core.Simulation;
using Simmer.Core.Tests.Fakes;
using Xunit;

namespace Simmer.Core.Tests.Scenarios;

public sealed class ProvisionalReRunStartPlanTests
{
    [Fact]
    public async Task ExecuteAsync_PlaysStarterInGateAnnouncement()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(prompts);
        var plan = new ProvisionalReRunStartPlan(ctx, new Bib("11"));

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
    public async Task ExecuteAsync_PlaysJuryProvisionalReRunAnnouncement()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(prompts);
        var plan = new ProvisionalReRunStartPlan(ctx, new Bib("11"));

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
            p.Persona == "Jury" && (p.Text.Contains("provisional") || p.Text.Contains("re-run")),
            "should announce provisional re-run");
    }

    [Fact]
    public async Task ExecuteAsync_UpdatesExpectedStatusToFinished()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(prompts);
        var plan = new ProvisionalReRunStartPlan(ctx, new Bib("11"));

        var skier = new SkierState { Bib = new Bib("11"), Status = SkierStatus.InGate };

        // Act
        await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert - after provisional re-run start, expected status should be Finished
        var expectedStatus = ctx.Log.GetExpectedStatus("11");
        expectedStatus.Should().Be(ExpectedRaceStatus.Finished,
            "re-run racer who starts should be expected to finish");
    }

    [Fact]
    public async Task ExecuteAsync_ExecutesStartSequence()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(prompts);
        var plan = new ProvisionalReRunStartPlan(ctx, new Bib("11"));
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
        var plan = new ProvisionalReRunStartPlan(ctx, new Bib("11"));

        var skier = new SkierState { Bib = new Bib("11"), Status = SkierStatus.InGate };

        // Act
        var result = await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert
        result.Should().BeTrue("provisional re-run start should actually start the racer");
    }

    [Fact]
    public void WillStart_ReturnsTrue()
    {
        // Arrange
        var ctx = CreateTestContext(new FakePromptPlayer());
        var plan = new ProvisionalReRunStartPlan(ctx, new Bib("11"));

        // Assert
        plan.WillStart.Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_AnnouncementsInCorrectOrder()
    {
        // Arrange
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(prompts);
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

    [Fact]
    public async Task ExecuteAsync_JuryAnnouncementExpectsResponse()
    {
        // Arrange
        var parrot = new FakeParrotOrchestrator();
        var prompts = new FakePromptPlayer();
        var ctx = CreateTestContext(prompts, parrot);
        var plan = new ProvisionalReRunStartPlan(ctx, new Bib("11"));

        var skier = new SkierState { Bib = new Bib("11"), Status = SkierStatus.InGate };

        // Act
        await plan.ExecuteAsync(
            skier,
            nextSkier: null,
            bibsOnCourse: new List<Bib>(),
            startSequence: () => Task.CompletedTask,
            CancellationToken.None);

        // Assert - jury prompt should have expected call
        prompts.Prompts.Should().Contain(p =>
            p.Persona == "Jury" && p.HasExpectedResponse,
            "jury announcement should expect a response");
    }

    [Fact]
    public void ExpectedStatusIfNoStart_ReturnsNotStarted()
    {
        // Arrange
        var ctx = CreateTestContext(new FakePromptPlayer());
        var plan = new ProvisionalReRunStartPlan(ctx, new Bib("11"));

        // Assert
        plan.ExpectedStatusIfNoStart.Should().Be(SkierStatus.NotStarted);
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
