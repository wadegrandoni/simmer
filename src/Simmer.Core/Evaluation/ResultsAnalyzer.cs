using Simmer.Core.NatFIS;
using Simmer.Core.NatFIS.Models;
using Simmer.Core.Simulation;

namespace Simmer.Core.Evaluation;

public class ResultsAnalyzer
{
    public EvaluationResult Compare(SimulationLog simulationLog, Race actualResults)
    {
        var result = new EvaluationResult();

        // Get expected finish order from simulation
        var expectedFinishes = simulationLog.GetExpectedFinishOrder().ToList();

        // Get actual finish order from the NatFIS file
        var actualFinishes = GetActualFinishOrder(actualResults).ToList();

        result.TotalExpectedBibs = expectedFinishes.Count;
        result.TotalActualBibs = actualFinishes.Count;

        // Find missing bibs (expected but not in actual)
        var missingBibs = expectedFinishes.Except(actualFinishes).ToList();
        result.MissingFinishes = missingBibs.Count;

        foreach (var bib in missingBibs)
        {
            result.Discrepancies.Add(new BibDiscrepancy
            {
                Bib = bib,
                Issue = "Missing finish - expected but not recorded",
                ExpectedPosition = expectedFinishes.IndexOf(bib) + 1
            });
        }

        // Find spurious bibs (in actual but not expected)
        var spuriousBibs = actualFinishes.Except(expectedFinishes).ToList();
        result.SpuriousTimes = spuriousBibs.Count;

        foreach (var bib in spuriousBibs)
        {
            result.Discrepancies.Add(new BibDiscrepancy
            {
                Bib = bib,
                Issue = "Spurious time - recorded but not expected",
                ActualPosition = actualFinishes.IndexOf(bib) + 1
            });
        }

        // Check order of matching bibs
        var commonBibs = expectedFinishes.Intersect(actualFinishes).ToList();
        int outOfOrder = 0;
        int correctlyOrdered = 0;

        foreach (var bib in commonBibs)
        {
            var expectedPos = expectedFinishes.IndexOf(bib);
            var actualPos = actualFinishes.IndexOf(bib);

            if (expectedPos == actualPos)
            {
                correctlyOrdered++;
            }
            else
            {
                outOfOrder++;
                result.Discrepancies.Add(new BibDiscrepancy
                {
                    Bib = bib,
                    Issue = "Wrong position",
                    ExpectedPosition = expectedPos + 1,
                    ActualPosition = actualPos + 1
                });
            }
        }

        result.OutOfOrderFinishes = outOfOrder;
        result.CorrectBibs = correctlyOrdered;

        // Calculate score
        result.Score = CalculateScore(result);
        result.Grade = GetGrade(result.Score);

        return result;
    }

    public EvaluationResult CompareFiles(string simulationLogPath, string actualResultsPath)
    {
        // For now, this would require a serialized simulation log
        // In practice, we compare the simulation log object with the parsed NatFIS file
        var parser = new NatFISParser();
        var actualResults = parser.Parse(actualResultsPath);

        // We'd need to load the simulation log from somewhere
        // For now, return empty result
        return new EvaluationResult();
    }

    private static IEnumerable<string> GetActualFinishOrder(Race race)
    {
        // Get competitors who have a Time1 with a valid finish (Status = 1)
        return race.Competitors
            .Where(c => c.Time1 != null && c.Time1.IsFinished)
            .OrderBy(c => c.Time1!.MicroFinish)
            .Select(c => c.Bib);
    }

    private static double CalculateScore(EvaluationResult result)
    {
        if (result.TotalExpectedBibs == 0) return 0;

        // Scoring:
        // - Each correct bib in correct position: full points
        // - Each missing finish: heavy penalty
        // - Each spurious time: moderate penalty
        // - Each out-of-order: light penalty

        double maxPoints = result.TotalExpectedBibs * 100;
        double earnedPoints = result.CorrectBibs * 100;

        // Penalties
        earnedPoints -= result.MissingFinishes * 100; // Full penalty for missing
        earnedPoints -= result.SpuriousTimes * 50;    // Half penalty for spurious
        earnedPoints -= result.OutOfOrderFinishes * 25; // Quarter penalty for wrong order

        double score = Math.Max(0, earnedPoints / maxPoints * 100);
        return Math.Round(score, 1);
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
