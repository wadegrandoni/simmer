using Simmer.Core.NatFIS.Models;
using Simmer.Core.Simulation;

namespace Simmer.Core.Evaluation;

/// <summary>
/// Verifies that race statuses in NatFIS match expected statuses from simulation.
/// </summary>
public sealed class StatusVerifier
{
    /// <summary>
    /// Verification result for a single bib.
    /// </summary>
    public sealed record StatusVerificationResult(
        string Bib,
        ExpectedRaceStatus ExpectedStatus,
        int? ActualStatusCode,
        bool Passed,
        string? Error
    );

    /// <summary>
    /// Overall verification result.
    /// </summary>
    public sealed record VerificationResult(
        IReadOnlyList<StatusVerificationResult> Results,
        int Passed,
        int Failed,
        bool AllPassed
    );

    /// <summary>
    /// Verifies expected statuses against the actual race results.
    /// </summary>
    /// <param name="expected">Expected statuses from simulation log.</param>
    /// <param name="race">The race with actual results from NatFIS.</param>
    /// <returns>Verification result with details for each bib.</returns>
    public VerificationResult VerifyStatuses(
        IReadOnlyDictionary<string, ExpectedRaceStatus> expected,
        Race race)
    {
        var results = new List<StatusVerificationResult>();
        int passed = 0;
        int failed = 0;

        foreach (var kvp in expected)
        {
            var bib = kvp.Key;
            var expectedStatus = kvp.Value;

            var competitor = race.Competitors.FirstOrDefault(c => c.Bib == bib);
            if (competitor is null)
            {
                results.Add(new StatusVerificationResult(
                    bib,
                    expectedStatus,
                    null,
                    false,
                    $"Competitor not found in race results"
                ));
                failed++;
                continue;
            }

            var time1 = competitor.Time1;
            if (time1 is null)
            {
                results.Add(new StatusVerificationResult(
                    bib,
                    expectedStatus,
                    null,
                    false,
                    $"No Time1 record for competitor"
                ));
                failed++;
                continue;
            }

            var ok = expectedStatus switch
            {
                ExpectedRaceStatus.Finished => time1.IsFinished,
                ExpectedRaceStatus.Dnf => time1.IsDNF,
                ExpectedRaceStatus.Dns => time1.IsDNS,
                ExpectedRaceStatus.Dsq => time1.IsDSQ,
                ExpectedRaceStatus.ReRun => time1.IsFinished,  // Re-run racers should finish after provisional re-run
                _ => false
            };

            if (ok)
            {
                results.Add(new StatusVerificationResult(
                    bib,
                    expectedStatus,
                    time1.Status,
                    true,
                    null
                ));
                passed++;
            }
            else
            {
                var actualStatusName = GetStatusName(time1.Status);
                results.Add(new StatusVerificationResult(
                    bib,
                    expectedStatus,
                    time1.Status,
                    false,
                    $"Expected {expectedStatus}, got {actualStatusName} (status code {time1.Status})"
                ));
                failed++;
            }
        }

        return new VerificationResult(
            results,
            passed,
            failed,
            failed == 0
        );
    }

    /// <summary>
    /// Verifies that a specific bib has the expected DNF status and no finish time.
    /// </summary>
    /// <param name="bib">The bib to verify.</param>
    /// <param name="race">The race with actual results.</param>
    /// <returns>Verification errors (empty if passed).</returns>
    public List<string> VerifyDnfStatus(string bib, Race race)
    {
        var errors = new List<string>();

        var competitor = race.Competitors.FirstOrDefault(c => c.Bib == bib);
        if (competitor is null)
        {
            errors.Add($"Bib {bib}: Competitor not found in race results");
            return errors;
        }

        var time1 = competitor.Time1;
        if (time1 is null)
        {
            errors.Add($"Bib {bib}: No Time1 record");
            return errors;
        }

        // Check status is DNF (status code 2)
        if (!time1.IsDNF)
        {
            var actualStatusName = GetStatusName(time1.Status);
            errors.Add($"Bib {bib}: Expected DNF status, got {actualStatusName} (code {time1.Status})");
        }

        // Check there's no finish time recorded
        if (time1.MicroFinish > 0)
        {
            errors.Add($"Bib {bib}: DNF should not have a finish time recorded, but found {time1.ElapsedDisplay}");
        }

        return errors;
    }

    /// <summary>
    /// Verifies that a specific bib has the expected DSQ status with correct gate number.
    /// DSQ'd racers should still have a finish time (they crossed the finish).
    /// </summary>
    /// <param name="bib">The bib to verify.</param>
    /// <param name="expectedGateNumber">The expected gate number where the infraction occurred.</param>
    /// <param name="race">The race with actual results.</param>
    /// <returns>Verification errors (empty if passed).</returns>
    public List<string> VerifyDsqStatus(string bib, int expectedGateNumber, Race race)
    {
        var errors = new List<string>();

        var competitor = race.Competitors.FirstOrDefault(c => c.Bib == bib);
        if (competitor is null)
        {
            errors.Add($"Bib {bib}: Competitor not found in race results");
            return errors;
        }

        var time1 = competitor.Time1;
        if (time1 is null)
        {
            errors.Add($"Bib {bib}: No Time1 record");
            return errors;
        }

        // Check status is DSQ (status code 4)
        if (!time1.IsDSQ)
        {
            var actualStatusName = GetStatusName(time1.Status);
            errors.Add($"Bib {bib}: Expected DSQ status, got {actualStatusName} (code {time1.Status})");
        }

        // DSQ'd racers should still have a finish time (they crossed the finish)
        if (time1.MicroFinish <= 0)
        {
            errors.Add($"Bib {bib}: DSQ'd racer should have a finish time recorded");
        }

        // Check gate number matches
        if (!time1.GateNumber.HasValue)
        {
            errors.Add($"Bib {bib}: DSQ gate number not recorded (expected gate {expectedGateNumber})");
        }
        else if (time1.GateNumber.Value != expectedGateNumber)
        {
            errors.Add($"Bib {bib}: DSQ gate number mismatch - expected gate {expectedGateNumber}, found gate {time1.GateNumber.Value}");
        }

        return errors;
    }

    /// <summary>
    /// Gets a human-readable name for a status code.
    /// </summary>
    private static string GetStatusName(int status)
    {
        return status switch
        {
            0 => "No Record",
            1 => "Finished",
            2 => "DNF",
            3 => "DNS",
            4 => "DSQ",
            _ => $"Unknown ({status})"
        };
    }
}
