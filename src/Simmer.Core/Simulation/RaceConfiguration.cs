namespace Simmer.Core.Simulation;

/// <summary>
/// Default values for start interval settings per discipline.
/// </summary>
public record StartIntervalDefaults(
    int DefaultSeconds,
    int MinSeconds,
    int MaxSeconds,
    double DefaultVariability,
    double MinVariability,
    double MaxVariability,
    bool UseGoCommand,
    bool ShowCountdown);

public class RaceConfiguration
{
    public required string RaceName { get; set; }
    public required string RaceType { get; set; }
    public required string Gender { get; set; }
    public int CompetitorCount { get; set; }
    public double SimulationSpeed { get; set; } = 1.0;
    public int AverageRunTimeSeconds { get; set; } = 45;
    public int InterStartIntervalSeconds { get; set; } = 30;

    /// <summary>
    /// Maximum variability (+/-) in seconds for start timing.
    /// </summary>
    public double StartIntervalVariabilitySeconds { get; set; } = 5.0;

    /// <summary>
    /// Whether to use explicit GO command (true for SL).
    /// </summary>
    public bool UseExplicitGoCommand { get; set; }

    /// <summary>
    /// Whether to show countdown timer in UI (true for GS/SG/DH, false for SL).
    /// </summary>
    public bool ShowCountdownTimer { get; set; } = true;

    /// <summary>
    /// Whether to use full interval mode where certain athletes wait for the previous to finish.
    /// When enabled: first forerunner, last forerunner, and last racer wait for previous to finish.
    /// </summary>
    public bool UseFullInterval { get; set; } = true;

    /// <summary>
    /// Whether to skip forerunners and start directly with the first racer.
    /// When enabled, forerunners are not processed in simulation and excluded from evaluation.
    /// </summary>
    public bool SkipForerunners { get; set; } = false;

    /// <summary>
    /// Percentage of racers that will DNF (0-20).
    /// Racers are randomly selected at race start based on this percentage.
    /// </summary>
    public int DnfPercentage { get; set; } = 0;

    /// <summary>
    /// Percentage of racers that will DNS (0-10).
    /// Racers are randomly selected at race start based on this percentage.
    /// </summary>
    public int DnsPercentage { get; set; } = 0;

    /// <summary>
    /// Whether DNS racers should be rescheduled for a provisional start later in the race.
    /// When enabled, DNS racers will be inserted randomly into the remaining start order
    /// (but never as the last racer). The last racer in the original start list will also
    /// be excluded from DNS selection for safety reasons.
    /// </summary>
    public bool ResendDnsLater { get; set; } = false;

    /// <summary>
    /// Percentage of racers that will be DSQ'd by Jury (0-20).
    /// DSQ'd racers finish and get times, but are disqualified for infractions like
    /// straddling a gate. The timing operator should NOT respond to jury DSQ communications.
    /// Racers are randomly selected at race start based on this percentage.
    /// </summary>
    public int JuryDsqPercentage { get; set; } = 0;

    /// <summary>
    /// Number of false start/finish events that can occur per race (0-4).
    /// False starts simulate skiers hitting the start wand with poles.
    /// False finishes simulate birds or snowflakes triggering the beam.
    /// </summary>
    public int FalseStartFinishCount { get; set; } = 0;

    /// <summary>
    /// Number of re-runs per race (0-4).
    /// A re-run occurs when a skier stops mid-run due to an uncontrollable event
    /// (broken gate, bear on course, course crew interference) and is granted
    /// a provisional re-run later in the race.
    /// </summary>
    public int ReRunCount { get; set; } = 0;

    /// <summary>
    /// Minimum seconds between "sight X" and "finish X" calls (before speed adjustment).
    /// </summary>
    public double SightToFinishMinSeconds { get; set; } = 4.0;

    /// <summary>
    /// Maximum seconds between "sight X" and "finish X" calls (before speed adjustment).
    /// </summary>
    public double SightToFinishMaxSeconds { get; set; } = 10.0;

    /// <summary>
    /// Gets the default start interval settings for a given race type.
    /// </summary>
    public static StartIntervalDefaults GetStartIntervalDefaults(string raceType)
    {
        return raceType.ToUpperInvariant() switch
        {
            // GS: 60s default, 30s min (ICR), +/- 5s variability, countdown, no GO
            "GS" => new StartIntervalDefaults(60, 30, 120, 5.0, 0, 10.0, false, true),
            // SG: 60s default, 40s min (ICR), +/- 5s variability, countdown, no GO
            "SG" => new StartIntervalDefaults(60, 40, 120, 5.0, 0, 10.0, false, true),
            // SL: 30s default, 20s min (ICR), +/- 10s variability, no countdown, GO command
            "SL" => new StartIntervalDefaults(30, 20, 60, 10.0, 0, 15.0, true, false),
            // DH: 60s default, 40s min (like SG), +/- 5s variability, countdown, no GO
            "DH" => new StartIntervalDefaults(60, 40, 120, 5.0, 0, 10.0, false, true),
            // Default to SL behavior
            _ => new StartIntervalDefaults(30, 20, 60, 10.0, 0, 15.0, true, false)
        };
    }

    public TimeSpan GetRunTime()
    {
        return TimeSpan.FromSeconds(AverageRunTimeSeconds / SimulationSpeed);
    }

    /// <summary>
    /// Gets the inter-start interval with optional variability applied.
    /// </summary>
    public TimeSpan GetInterStartInterval(Random? random = null)
    {
        var baseSeconds = (double)InterStartIntervalSeconds;

        if (random != null && StartIntervalVariabilitySeconds > 0)
        {
            // Apply variability: random offset between -variability and +variability
            var variance = (random.NextDouble() * 2 - 1) * StartIntervalVariabilitySeconds;
            baseSeconds += variance;
        }

        return TimeSpan.FromSeconds(baseSeconds / SimulationSpeed);
    }

    public TimeSpan GetSightToFinishDelay(Random random)
    {
        // Time between "sight X" and "finish X" calls - randomized between min and max
        var delaySeconds = SightToFinishMinSeconds +
            random.NextDouble() * (SightToFinishMaxSeconds - SightToFinishMinSeconds);
        return TimeSpan.FromSeconds(delaySeconds / SimulationSpeed);
    }
}
