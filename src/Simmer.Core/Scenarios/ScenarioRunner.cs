namespace Simmer.Core.Scenarios;

/// <summary>
/// Executes a scenario by processing events and running matching steps.
/// </summary>
public sealed class ScenarioRunner
{
    private readonly ScenarioDefinition _scenario;
    private readonly ScenarioContext _ctx;
    private readonly HashSet<IScenarioStep> _completed = new();
    private readonly object _lock = new();

    /// <summary>
    /// Creates a new scenario runner.
    /// </summary>
    /// <param name="scenario">The scenario definition to execute.</param>
    /// <param name="ctx">The runtime context.</param>
    public ScenarioRunner(ScenarioDefinition scenario, ScenarioContext ctx)
    {
        _scenario = scenario;
        _ctx = ctx;
    }

    /// <summary>
    /// Gets whether the scenario has completed all steps.
    /// </summary>
    public bool IsComplete
    {
        get
        {
            lock (_lock)
            {
                return _completed.Count >= _scenario.Steps.Count;
            }
        }
    }

    /// <summary>
    /// Gets the number of completed steps.
    /// </summary>
    public int CompletedStepCount
    {
        get
        {
            lock (_lock)
            {
                return _completed.Count;
            }
        }
    }

    /// <summary>
    /// Processes a simulation event and executes any matching steps.
    /// </summary>
    /// <param name="evt">The event to process.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task OnEventAsync(ScenarioEvent evt, CancellationToken ct)
    {
        foreach (var step in _scenario.Steps)
        {
            bool shouldExecute;
            lock (_lock)
            {
                if (_completed.Contains(step)) continue;
                if (!step.CanStart(_ctx, evt)) continue;
                shouldExecute = true;
            }

            if (shouldExecute)
            {
                await step.ExecuteAsync(_ctx, ct);
                lock (_lock)
                {
                    _completed.Add(step);
                }
            }
        }
    }

    /// <summary>
    /// Verifies all outcome expectations.
    /// </summary>
    /// <returns>List of verification errors (empty if all passed).</returns>
    public List<string> VerifyOutcomes()
    {
        var outcomeCtx = new ScenarioOutcomeContext
        {
            Log = _ctx.Log,
            TargetBib = _ctx.TargetBib
        };

        foreach (var outcome in _scenario.Outcomes)
        {
            try
            {
                outcome.Verify(outcomeCtx);
            }
            catch (Exception ex)
            {
                outcomeCtx.Errors.Add($"{outcome.Description}: {ex.Message}");
            }
        }

        return outcomeCtx.Errors;
    }
}
