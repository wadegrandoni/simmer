namespace Simmer.Core.Evaluation;

public class BibDiscrepancy
{
    public string Bib { get; set; } = string.Empty;
    public string Issue { get; set; } = string.Empty;
    public int? ExpectedPosition { get; set; }
    public int? ActualPosition { get; set; }
}

public class EvaluationResult
{
    public int TotalExpectedBibs { get; set; }
    public int TotalActualBibs { get; set; }
    public int CorrectBibs { get; set; }
    public int MissingFinishes { get; set; }
    public int SpuriousTimes { get; set; }
    public int OutOfOrderFinishes { get; set; }
    public double Score { get; set; }
    public string Grade { get; set; } = string.Empty;
    public List<BibDiscrepancy> Discrepancies { get; set; } = new();

    // DNS tracking
    public int ExpectedDnsCount { get; set; }
    public int CorrectDnsCount { get; set; }
    public List<string> DnsRecordedAsFinish { get; set; } = new();
    public List<string> DnsMissingRecord { get; set; } = new();

    public bool IsPerfect => Score >= 100.0;

    public string GetSummary()
    {
        return $"Score: {Score:F1}% ({Grade})\n" +
               $"Correct: {CorrectBibs}/{TotalExpectedBibs}\n" +
               $"Missing: {MissingFinishes}\n" +
               $"Spurious: {SpuriousTimes}\n" +
               $"Out of order: {OutOfOrderFinishes}";
    }
}
