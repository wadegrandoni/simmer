namespace Simmer.Core.Scenarios.StartPlans;

/// <summary>
/// Configuration for pre-start scenarios like DNS.
/// </summary>
public class StartScenarioConfiguration
{
    /// <summary>
    /// Whether start scenarios are enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Percentage of racers that should DNS (0-100).
    /// </summary>
    public int DnsPercentage { get; set; } = 0;

    /// <summary>
    /// Pre-selected bibs that will DNS (populated at race start).
    /// </summary>
    public HashSet<string> DnsBibs { get; } = new();

    /// <summary>
    /// Whether DNS racers should be rescheduled for a provisional start later in the race.
    /// When enabled, DNS racers will be inserted randomly into the remaining start order
    /// (but never as the last racer).
    /// </summary>
    public bool ResendDnsLater { get; set; } = false;
}
