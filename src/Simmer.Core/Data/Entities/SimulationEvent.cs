namespace Simmer.Core.Data.Entities;

public class SimulationEvent
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public DateTime Timestamp { get; set; }
    public required string EventType { get; set; }
    public int Bib { get; set; }
    public string? Details { get; set; }

    public TrainingSession? Session { get; set; }
}
