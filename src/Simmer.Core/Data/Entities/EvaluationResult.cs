namespace Simmer.Core.Data.Entities;

public class EvaluationResult
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public DateTime EvaluatedAt { get; set; }
    public int TotalBibs { get; set; }
    public int CorrectBibs { get; set; }
    public int MissingFinishes { get; set; }
    public int SpuriousTimes { get; set; }
    public double Score { get; set; }
    public string? Details { get; set; }

    public TrainingSession? Session { get; set; }
}
