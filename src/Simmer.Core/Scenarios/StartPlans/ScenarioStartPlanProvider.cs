using System.Runtime.Versioning;
using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.StartPlans;

/// <summary>
/// Start plan provider that routes to scenario-specific plans based on configuration.
/// Randomly selects racers for DNS based on the configured percentage.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ScenarioStartPlanProvider : IStartPlanProvider
{
    private readonly ScenarioContext _scenarioContext;
    private readonly StartScenarioConfiguration _config;
    private readonly IDnsRetryTracker? _dnsRetryTracker;
    private readonly HashSet<string> _provisionalBibs = new();
    private readonly HashSet<string> _provisionalReRunBibs = new();
    private readonly Dictionary<string, int> _bibPositions = new();

    /// <summary>
    /// Creates a new scenario start plan provider.
    /// </summary>
    /// <param name="scenarioContext">The scenario context for DNS plans.</param>
    /// <param name="config">The start scenario configuration.</param>
    /// <param name="allRacers">List of all racers to select DNS from.</param>
    /// <param name="dnsRetryTracker">Optional tracker for DNS retry feature.</param>
    public ScenarioStartPlanProvider(
        ScenarioContext scenarioContext,
        StartScenarioConfiguration config,
        IReadOnlyList<Bib> allRacers,
        IDnsRetryTracker? dnsRetryTracker = null)
    {
        _scenarioContext = scenarioContext;
        _config = config;
        _dnsRetryTracker = dnsRetryTracker;

        // Build position lookup for non-forerunner racers
        var position = 0;
        foreach (var bib in allRacers.Where(b => !b.IsForerunner))
        {
            _bibPositions[bib.Value] = position++;
        }

        // Pre-select random DNS racers based on percentage
        if (_config.Enabled)
        {
            SelectRandomDnsRacers(allRacers);
        }
    }

    /// <summary>
    /// Randomly selects racers to DNS based on the configured percentage.
    /// Excludes forerunners from DNS selection.
    /// When ResendDnsLater is enabled, also excludes the last racer (safety requirement).
    /// </summary>
    private void SelectRandomDnsRacers(IReadOnlyList<Bib> allRacers)
    {
        if (_config.DnsPercentage <= 0 || allRacers.Count == 0)
            return;

        var random = new Random();

        // Filter out forerunners - only regular racers can DNS
        var eligibleRacers = allRacers
            .Where(b => !b.IsForerunner)
            .ToList();

        // If DNS retry is enabled, exclude the last 2 racers (safety requirement)
        // This prevents freezes when DNS'd skier triggers full interval wait for last racer
        if (_config.ResendDnsLater && eligibleRacers.Count > 2)
        {
            eligibleRacers = eligibleRacers.Take(eligibleRacers.Count - 2).ToList();
        }

        if (eligibleRacers.Count == 0)
            return;

        // Calculate how many racers should DNS
        var dnsCount = (int)Math.Ceiling(eligibleRacers.Count * _config.DnsPercentage / 100.0);

        // Randomly select racers for DNS
        var selectedForDns = eligibleRacers
            .OrderBy(_ => random.Next())
            .Take(dnsCount)
            .ToList();

        foreach (var bib in selectedForDns)
        {
            _config.DnsBibs.Add(bib.Value);
        }
    }

    /// <summary>
    /// Marks a bib as scheduled for provisional start (DNS retry).
    /// </summary>
    /// <param name="bib">The bib to mark as provisional.</param>
    public void MarkAsProvisional(Bib bib)
    {
        _provisionalBibs.Add(bib.Value);
    }

    /// <summary>
    /// Marks a bib as scheduled for provisional re-run start.
    /// </summary>
    /// <param name="bib">The bib to mark for provisional re-run.</param>
    public void MarkAsProvisionalReRun(Bib bib)
    {
        _provisionalReRunBibs.Add(bib.Value);
    }

    /// <summary>
    /// Checks if a bib is scheduled for provisional start.
    /// </summary>
    /// <param name="bib">The bib to check.</param>
    /// <returns>True if the bib is scheduled for provisional start.</returns>
    public bool IsProvisional(Bib bib)
    {
        return _provisionalBibs.Contains(bib.Value);
    }

    /// <summary>
    /// Checks if a bib is scheduled for provisional re-run start.
    /// </summary>
    /// <param name="bib">The bib to check.</param>
    /// <returns>True if the bib is scheduled for provisional re-run start.</returns>
    public bool IsProvisionalReRun(Bib bib)
    {
        return _provisionalReRunBibs.Contains(bib.Value);
    }

    /// <inheritdoc />
    public IStartPlan GetPlanFor(SkierState skier)
    {
        // Check if this is a provisional re-run start
        if (_provisionalReRunBibs.Contains(skier.Bib.Value))
        {
            return new ProvisionalReRunStartPlan(_scenarioContext, skier.Bib);
        }

        // Check if this is a provisional DNS start
        if (_provisionalBibs.Contains(skier.Bib.Value))
        {
            return new ProvisionalDnsStartPlan(_scenarioContext, skier.Bib);
        }

        // Check if this skier is in the DNS list
        if (_config.DnsBibs.Contains(skier.Bib.Value))
        {
            // If retry is enabled and we have a tracker, use DNS with retry
            if (_config.ResendDnsLater && _dnsRetryTracker != null)
            {
                var position = _bibPositions.TryGetValue(skier.Bib.Value, out var pos) ? pos : 0;
                return new DnsWithRetryStartPlan(
                    _scenarioContext,
                    skier.Bib,
                    _dnsRetryTracker,
                    MarkAsProvisional,
                    position);
            }

            return new DnsStartPlan(_scenarioContext, skier.Bib);
        }

        // Default to normal start
        return new DefaultStartPlan();
    }
}
