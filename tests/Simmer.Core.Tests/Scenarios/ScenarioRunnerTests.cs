using Simmer.Core.Parrot.Services;
using Simmer.Core.Scenarios;
using Simmer.Core.Simulation;
using Simmer.Core.Tests.Fakes;
using Xunit;

namespace Simmer.Core.Tests.Scenarios;

public sealed class ScenarioRunnerTests
{
    [Fact]
    public async Task Runs_step_when_trigger_matches()
    {
        // Arrange
        var step = new TestStep(ScenarioEventType.SkierStarted);
        var scenario = new ScenarioDefinition(
            "test-1",
            "Test Scenario",
            new[] { step },
            Array.Empty<IOutcomeExpectation>()
        );

        var ctx = CreateTestContext();
        var runner = new ScenarioRunner(scenario, ctx);

        // Act
        await runner.OnEventAsync(
            new ScenarioEvent(ScenarioEventType.SkierStarted, new Bib(65)),
            CancellationToken.None
        );

        // Assert
        Assert.True(step.Executed);
        Assert.True(runner.IsComplete);
    }

    [Fact]
    public async Task Does_not_run_step_when_trigger_does_not_match()
    {
        // Arrange
        var step = new TestStep(ScenarioEventType.SkierStarted);
        var scenario = new ScenarioDefinition(
            "test-2",
            "Test Scenario",
            new[] { step },
            Array.Empty<IOutcomeExpectation>()
        );

        var ctx = CreateTestContext();
        var runner = new ScenarioRunner(scenario, ctx);

        // Act - send a different event type
        await runner.OnEventAsync(
            new ScenarioEvent(ScenarioEventType.RaceCompleted),
            CancellationToken.None
        );

        // Assert
        Assert.False(step.Executed);
        Assert.False(runner.IsComplete);
    }

    [Fact]
    public async Task Does_not_run_step_twice()
    {
        // Arrange
        var step = new TestStep(ScenarioEventType.SkierStarted);
        var scenario = new ScenarioDefinition(
            "test-3",
            "Test Scenario",
            new[] { step },
            Array.Empty<IOutcomeExpectation>()
        );

        var ctx = CreateTestContext();
        var runner = new ScenarioRunner(scenario, ctx);

        // Act - send same event twice
        await runner.OnEventAsync(
            new ScenarioEvent(ScenarioEventType.SkierStarted, new Bib(65)),
            CancellationToken.None
        );
        await runner.OnEventAsync(
            new ScenarioEvent(ScenarioEventType.SkierStarted, new Bib(66)),
            CancellationToken.None
        );

        // Assert
        Assert.Equal(1, step.ExecutionCount);
    }

    private static ScenarioContext CreateTestContext()
    {
        return new ScenarioContext
        {
            Parrot = new FakeParrotOrchestrator(),
            Prompts = new FakePromptPlayer(),
            Log = new SimulationLog(),
            SimulatorHooks = new FakeRaceSimulatorHooks(),
            CancellationToken = CancellationToken.None,
            TargetBib = new Bib(65)
        };
    }

    private sealed class TestStep : IScenarioStep
    {
        private readonly ScenarioEventType _triggerType;

        public TestStep(ScenarioEventType triggerType)
        {
            _triggerType = triggerType;
        }

        public bool Executed { get; private set; }
        public int ExecutionCount { get; private set; }

        public bool CanStart(ScenarioContext ctx, ScenarioEvent evt)
        {
            return evt.Type == _triggerType;
        }

        public Task ExecuteAsync(ScenarioContext ctx, CancellationToken ct)
        {
            Executed = true;
            ExecutionCount++;
            return Task.CompletedTask;
        }
    }
}
