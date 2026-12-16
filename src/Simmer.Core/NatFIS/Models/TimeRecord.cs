namespace Simmer.Core.NatFIS.Models;

/// <summary>
/// Represents timing data for a competitor's run in a NatFIS file.
/// </summary>
public class TimeRecord
{
    // NatFIS Status codes
    public const int StatusNoRecord = 0;
    public const int StatusFinished = 1;
    public const int StatusDNF = 2;
    public const int StatusDNS = 3;
    public const int StatusDSQ = 4;

    public int Status { get; set; }
    public long MicroStart { get; set; }
    public long MicroFinish { get; set; }
    public long MicroElapsed { get; set; }

    /// <summary>
    /// Gate number where a DSQ infraction occurred.
    /// Only valid when <see cref="IsDSQ"/> is true (Status=4).
    /// DSQ'd racers still have finish times - they crossed the finish but were disqualified by the Jury.
    /// </summary>
    public int? GateNumber { get; set; }

    public bool IsFinished => Status == StatusFinished;
    public bool IsDNF => Status == StatusDNF;
    public bool IsDNS => Status == StatusDNS;
    public bool IsDSQ => Status == StatusDSQ;

    public TimeSpan? ElapsedTime => MicroElapsed > 0
        ? TimeSpan.FromTicks(MicroElapsed / 100)
        : null;

    public string ElapsedDisplay
    {
        get
        {
            if (MicroElapsed <= 0) return "-";
            var elapsed = TimeSpan.FromTicks(MicroElapsed / 100);
            return $"{(int)elapsed.TotalMinutes}:{elapsed.Seconds:D2}.{elapsed.Milliseconds / 10:D2}";
        }
    }
}
