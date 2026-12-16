using System.Runtime.Versioning;
using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.FinishPlans;

/// <summary>
/// Configuration for scenario-based finish plan selection.
/// </summary>
public class ScenarioConfiguration
{
    /// <summary>
    /// Whether scenarios are enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Percentage of racers that should DNF (0-100).
    /// </summary>
    public int DnfPercentage { get; set; } = 0;

    /// <summary>
    /// Pre-selected bibs that will DNF (populated at race start).
    /// </summary>
    public HashSet<string> DnfBibs { get; } = new();

    /// <summary>
    /// Percentage of racers that should be DSQ'd by Jury (0-100).
    /// DSQ'd racers still finish and get times, but are disqualified for infractions.
    /// </summary>
    public int DsqPercentage { get; set; } = 0;

    /// <summary>
    /// Pre-selected bibs that will be DSQ'd (populated at race start).
    /// </summary>
    public HashSet<string> DsqBibs { get; } = new();

    /// <summary>
    /// DSQ details including gate number and reason (keyed by bib value).
    /// </summary>
    public Dictionary<string, DsqInfo> DsqDetails { get; } = new();

    /// <summary>
    /// Number of re-runs per race (0-4).
    /// </summary>
    public int ReRunCount { get; set; } = 0;

    /// <summary>
    /// Pre-selected bibs that will get re-runs (populated at race start).
    /// </summary>
    public HashSet<string> ReRunBibs { get; } = new();
}

/// <summary>
/// Finish plan provider that routes to scenario-specific plans based on configuration.
/// Randomly selects racers for DNF and DSQ based on configured percentages.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ScenarioFinishPlanProvider : IFinishPlanProvider
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FinishPlanContext _finishPlanContext;
    private readonly ScenarioConfiguration _config;
    private readonly IReRunRetryTracker? _reRunTracker;
    private readonly Action<Bib>? _markAsProvisionalReRun;
    private readonly Dictionary<string, int> _bibPositions = new();
    private readonly HashSet<string> _executedReRunBibs = new();

    /// <summary>
    /// Creates a new scenario finish plan provider.
    /// </summary>
    /// <param name="scenarioContext">The scenario context for DNF/DSQ plans.</param>
    /// <param name="finishPlanContext">The finish plan context for default plans.</param>
    /// <param name="config">The scenario configuration.</param>
    /// <param name="allRacers">List of all racers to select from.</param>
    /// <param name="reRunTracker">Optional tracker for re-run feature.</param>
    /// <param name="markAsProvisionalReRun">Optional action to mark bib for provisional re-run start.</param>
    public ScenarioFinishPlanProvider(
        ScenarioContext scenarioContext,
        FinishPlanContext finishPlanContext,
        ScenarioConfiguration config,
        IReadOnlyList<Bib> allRacers,
        IReRunRetryTracker? reRunTracker = null,
        Action<Bib>? markAsProvisionalReRun = null)
    {
        _scenarioContext = scenarioContext;
        _finishPlanContext = finishPlanContext;
        _config = config;
        _reRunTracker = reRunTracker;
        _markAsProvisionalReRun = markAsProvisionalReRun;

        // Build position lookup for non-forerunner racers
        var position = 0;
        foreach (var bib in allRacers.Where(b => !b.IsForerunner))
        {
            _bibPositions[bib.Value] = position++;
        }

        // Pre-select random DNF, DSQ, and re-run racers based on configuration
        if (_config.Enabled)
        {
            SelectRandomReRunRacers(allRacers);
            SelectRandomDnfRacers(allRacers);
            SelectRandomDsqRacers(allRacers);
        }
    }

    /// <summary>
    /// Randomly selects racers for re-runs based on the configured count.
    /// Excludes forerunners and last 2 racers (need space for provisional re-run).
    /// </summary>
    private void SelectRandomReRunRacers(IReadOnlyList<Bib> allRacers)
    {
        if (_config.ReRunCount <= 0 || allRacers.Count == 0 || _reRunTracker == null)
            return;

        var random = new Random();

        // Filter out forerunners and last 2 racers (need space for provisional re-run)
        var eligibleRacers = allRacers
            .Where(b => !b.IsForerunner)
            .ToList();

        if (eligibleRacers.Count <= 3)
            return;

        // Exclude last 2 positions to ensure re-run can be scheduled
        eligibleRacers = eligibleRacers.Take(eligibleRacers.Count - 2).ToList();

        // Randomly select racers for re-run (up to configured count)
        var reRunCount = Math.Min(_config.ReRunCount, eligibleRacers.Count);
        var selectedForReRun = eligibleRacers
            .OrderBy(_ => random.Next())
            .Take(reRunCount)
            .ToList();

        foreach (var bib in selectedForReRun)
        {
            _config.ReRunBibs.Add(bib.Value);
        }
    }

    /// <summary>
    /// Randomly selects racers to DNF based on the configured percentage.
    /// Excludes forerunners and re-run racers from DNF selection.
    /// </summary>
    private void SelectRandomDnfRacers(IReadOnlyList<Bib> allRacers)
    {
        if (_config.DnfPercentage <= 0 || allRacers.Count == 0)
            return;

        var random = new Random();

        // Filter out forerunners and re-run racers - only regular racers can DNF
        var eligibleRacers = allRacers
            .Where(b => !b.IsForerunner && !_config.ReRunBibs.Contains(b.Value))
            .ToList();

        if (eligibleRacers.Count == 0)
            return;

        // Calculate how many racers should DNF
        var dnfCount = (int)Math.Ceiling(eligibleRacers.Count * _config.DnfPercentage / 100.0);

        // Randomly select racers for DNF
        var selectedForDnf = eligibleRacers
            .OrderBy(_ => random.Next())
            .Take(dnfCount)
            .ToList();

        foreach (var bib in selectedForDnf)
        {
            _config.DnfBibs.Add(bib.Value);
        }
    }

    /// <summary>
    /// Randomly selects racers to be DSQ'd by Jury based on the configured percentage.
    /// Excludes forerunners and racers already selected for DNF or re-run.
    /// DSQ'd racers will finish and get times, but are disqualified for infractions.
    /// </summary>
    private void SelectRandomDsqRacers(IReadOnlyList<Bib> allRacers)
    {
        if (_config.DsqPercentage <= 0 || allRacers.Count == 0)
            return;

        var random = new Random();

        // Filter out forerunners, DNF racers, and re-run racers - DSQ racers must finish normally
        var eligibleRacers = allRacers
            .Where(b => !b.IsForerunner && !_config.DnfBibs.Contains(b.Value) && !_config.ReRunBibs.Contains(b.Value))
            .ToList();

        if (eligibleRacers.Count == 0)
            return;

        // Calculate how many racers should be DSQ'd
        var dsqCount = (int)Math.Ceiling(eligibleRacers.Count * _config.DsqPercentage / 100.0);

        // Randomly select racers for DSQ
        var selectedForDsq = eligibleRacers
            .OrderBy(_ => random.Next())
            .Take(dsqCount)
            .ToList();

        // DSQ reasons and gate number generation
        var dsqReasons = new[]
        {
            "straddled gate {0}",
            "went wrong way through delay at gate {0}",
            "missed gate {0}",
            "straddled but continued past gate {0}"
        };

        foreach (var bib in selectedForDsq)
        {
            _config.DsqBibs.Add(bib.Value);

            // Generate random gate number (1-40 for typical slalom course)
            var gateNumber = random.Next(1, 41);
            var reasonTemplate = dsqReasons[random.Next(dsqReasons.Length)];
            var reason = string.Format(reasonTemplate, gateNumber);

            _config.DsqDetails[bib.Value] = new DsqInfo(bib, gateNumber, reason);
        }
    }

    /// <inheritdoc />
    public IFinishPlan GetPlanFor(SkierState skier)
    {
        // Check re-run first - but skip if already executed (provisional re-run gets DefaultFinishPlan)
        if (_config.ReRunBibs.Contains(skier.Bib.Value)
            && !_executedReRunBibs.Contains(skier.Bib.Value)
            && _reRunTracker != null
            && _markAsProvisionalReRun != null)
        {
            // Mark as executed so provisional re-run gets DefaultFinishPlan
            _executedReRunBibs.Add(skier.Bib.Value);

            var position = _bibPositions.TryGetValue(skier.Bib.Value, out var pos) ? pos : 0;
            return new ReRunFinishPlan(_scenarioContext, skier.Bib, _reRunTracker, _markAsProvisionalReRun, position);
        }

        // Check DSQ next - DSQ'd racers still finish but with jury announcement
        if (_config.DsqBibs.Contains(skier.Bib.Value) && _config.DsqDetails.TryGetValue(skier.Bib.Value, out var dsqInfo))
        {
            return new DsqFinishPlan(_scenarioContext, _finishPlanContext, dsqInfo);
        }

        // Check if this skier is in the DNF list
        if (_config.DnfBibs.Contains(skier.Bib.Value))
        {
            return new DnfAbandonedFinishPlan(_scenarioContext, skier.Bib);
        }

        // Default to normal finish
        return new DefaultFinishPlan(_finishPlanContext);
    }
}
