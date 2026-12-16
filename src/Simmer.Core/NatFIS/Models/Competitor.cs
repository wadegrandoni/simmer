namespace Simmer.Core.NatFIS.Models;

public class Competitor
{
    public string Bib { get; set; } = "";
    public string? Name { get; set; }
    public int StartNumber { get; set; }
    public string? Club { get; set; }
    public string? Nation { get; set; }
    public string? FISCode { get; set; }
    public string? NatCode { get; set; }
    public double FISPoints { get; set; }
    public double SeedPoints { get; set; }

    public TimeRecord? Time1 { get; set; }
    public TimeRecord? Time2 { get; set; }
}
