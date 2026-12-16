namespace Simmer.Core.NatFIS.Models;

public class Race
{
    public required string CurrentSex { get; set; }
    public Header? Header { get; set; }
    public List<Competitor> Competitors { get; set; } = new();
    public List<string> TimingLog { get; set; } = new();
}
