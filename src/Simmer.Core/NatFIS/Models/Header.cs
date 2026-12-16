namespace Simmer.Core.NatFIS.Models;

public class Header
{
    public string? RaceName { get; set; }
    public int RaceType { get; set; }
    public int NumRuns { get; set; }
    public string? RaceDate { get; set; }
    public string? Location { get; set; }
    public string? Organization { get; set; }
    public string? CourseName { get; set; }
    public int VerticalDrop { get; set; }
    public string? CourseSetter { get; set; }
    public int NumberOfGates { get; set; }
    public int StartElevation { get; set; }
    public int FinishElevation { get; set; }
    public string? HomologationNumber { get; set; }
}
