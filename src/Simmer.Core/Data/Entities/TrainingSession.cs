namespace Simmer.Core.Data.Entities;

public class TrainingSession
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public required string RaceName { get; set; }
    public required string RaceType { get; set; }
    public required string Gender { get; set; }
    public int CompetitorCount { get; set; }
    public double SimulationSpeed { get; set; }
    public string? NatFISFilePath { get; set; }
    public required string Status { get; set; }

    public ICollection<SimulationEvent> SimulationEvents { get; set; } = new List<SimulationEvent>();
    public ICollection<EvaluationResult> EvaluationResults { get; set; } = new List<EvaluationResult>();
}
