using Simmer.Core.Simulation;

namespace Simmer.Core.Evaluation;

public class ScoringEngine
{
    public EvaluationResult ScoreSimulation(
        IEnumerable<string> expectedFinishOrder,
        IEnumerable<string> actualFinishOrder)
    {
        // Normalize both lists to internal format (FA, FB, FC) for comparison
        var expected = expectedFinishOrder.Select(Bib.ToInternalFormat).ToList();
        var actual = actualFinishOrder.Select(Bib.ToInternalFormat).ToList();

        var result = new EvaluationResult
        {
            TotalExpectedBibs = expected.Count,
            TotalActualBibs = actual.Count
        };

        // Find missing bibs
        var missingBibs = expected.Except(actual).ToList();
        result.MissingFinishes = missingBibs.Count;

        foreach (var bib in missingBibs)
        {
            result.Discrepancies.Add(new BibDiscrepancy
            {
                Bib = Bib.ToDisplayFormat(bib),
                Issue = "Missing finish",
                ExpectedPosition = expected.IndexOf(bib) + 1
            });
        }

        // Find spurious bibs
        var spuriousBibs = actual.Except(expected).ToList();
        result.SpuriousTimes = spuriousBibs.Count;

        foreach (var bib in spuriousBibs)
        {
            result.Discrepancies.Add(new BibDiscrepancy
            {
                Bib = Bib.ToDisplayFormat(bib),
                Issue = "Spurious time",
                ActualPosition = actual.IndexOf(bib) + 1
            });
        }

        // Check position matching for common bibs
        var commonBibs = expected.Intersect(actual).ToList();
        int correct = 0;
        int outOfOrder = 0;

        foreach (var bib in commonBibs)
        {
            var expectedPos = expected.IndexOf(bib);
            var actualPos = actual.IndexOf(bib);

            if (expectedPos == actualPos)
            {
                correct++;
            }
            else
            {
                outOfOrder++;
                result.Discrepancies.Add(new BibDiscrepancy
                {
                    Bib = Bib.ToDisplayFormat(bib),
                    Issue = "Wrong position",
                    ExpectedPosition = expectedPos + 1,
                    ActualPosition = actualPos + 1
                });
            }
        }

        result.CorrectBibs = correct;
        result.OutOfOrderFinishes = outOfOrder;
        result.Score = CalculateScore(result);
        result.Grade = GetGrade(result.Score);

        return result;
    }

    private static double CalculateScore(EvaluationResult result)
    {
        if (result.TotalExpectedBibs == 0) return 100;

        // Each correct finish in correct position = full credit
        // Missing = full deduction
        // Spurious = half deduction
        // Wrong position = quarter deduction

        double pointsPerBib = 100.0 / result.TotalExpectedBibs;
        double totalPoints = 100.0;

        totalPoints -= result.MissingFinishes * pointsPerBib;
        totalPoints -= result.SpuriousTimes * (pointsPerBib * 0.5);
        totalPoints -= result.OutOfOrderFinishes * (pointsPerBib * 0.25);

        return Math.Max(0, Math.Round(totalPoints, 1));
    }

    private static string GetGrade(double score)
    {
        return score switch
        {
            >= 95 => "A+",
            >= 90 => "A",
            >= 85 => "B+",
            >= 80 => "B",
            >= 75 => "C+",
            >= 70 => "C",
            >= 60 => "D",
            _ => "F"
        };
    }
}
