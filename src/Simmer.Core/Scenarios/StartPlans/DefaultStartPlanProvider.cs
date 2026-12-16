using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.StartPlans;

/// <summary>
/// Default provider that returns normal start plans for all skiers.
/// </summary>
public sealed class DefaultStartPlanProvider : IStartPlanProvider
{
    /// <inheritdoc />
    public IStartPlan GetPlanFor(SkierState skier)
    {
        return new DefaultStartPlan();
    }
}
