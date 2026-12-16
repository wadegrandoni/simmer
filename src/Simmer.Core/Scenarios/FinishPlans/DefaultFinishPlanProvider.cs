using System.Runtime.Versioning;
using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.FinishPlans;

/// <summary>
/// Default provider that returns normal finish plans for all skiers.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DefaultFinishPlanProvider : IFinishPlanProvider
{
    private readonly FinishPlanContext _ctx;

    public DefaultFinishPlanProvider(FinishPlanContext ctx)
    {
        _ctx = ctx;
    }

    /// <inheritdoc />
    public IFinishPlan GetPlanFor(SkierState skier)
    {
        return new DefaultFinishPlan(_ctx);
    }
}
