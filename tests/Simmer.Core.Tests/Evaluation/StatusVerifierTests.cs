using Simmer.Core.Evaluation;
using Simmer.Core.NatFIS.Models;
using Simmer.Core.Simulation;
using Xunit;

namespace Simmer.Core.Tests.Evaluation;

public sealed class StatusVerifierTests
{
    private readonly StatusVerifier _verifier = new();

    [Fact]
    public void Passes_when_DNF_status_matches()
    {
        // Arrange
        var race = CreateRaceWithCompetitor("65", status: 2); // 2 = DNF
        var expected = new Dictionary<string, ExpectedRaceStatus>
        {
            ["65"] = ExpectedRaceStatus.Dnf
        };

        // Act
        var result = _verifier.VerifyStatuses(expected, race);

        // Assert
        Assert.True(result.AllPassed);
        Assert.Equal(1, result.Passed);
        Assert.Equal(0, result.Failed);
    }

    [Fact]
    public void Fails_when_DNF_expected_but_finished()
    {
        // Arrange
        var race = CreateRaceWithCompetitor("65", status: 1); // 1 = Finished
        var expected = new Dictionary<string, ExpectedRaceStatus>
        {
            ["65"] = ExpectedRaceStatus.Dnf
        };

        // Act
        var result = _verifier.VerifyStatuses(expected, race);

        // Assert
        Assert.False(result.AllPassed);
        Assert.Equal(0, result.Passed);
        Assert.Equal(1, result.Failed);
        Assert.Contains("Expected Dnf, got Finished", result.Results[0].Error);
    }

    [Fact]
    public void Fails_when_competitor_not_found()
    {
        // Arrange
        var race = CreateRaceWithCompetitor("99", status: 1);
        var expected = new Dictionary<string, ExpectedRaceStatus>
        {
            ["65"] = ExpectedRaceStatus.Dnf
        };

        // Act
        var result = _verifier.VerifyStatuses(expected, race);

        // Assert
        Assert.False(result.AllPassed);
        Assert.Contains("Competitor not found", result.Results[0].Error);
    }

    [Fact]
    public void VerifyDnfStatus_passes_when_DNF_and_no_finish_time()
    {
        // Arrange
        var race = CreateRaceWithCompetitor("65", status: 2, microFinish: 0);

        // Act
        var errors = _verifier.VerifyDnfStatus("65", race);

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void VerifyDnfStatus_fails_when_finish_time_recorded()
    {
        // Arrange
        var race = CreateRaceWithCompetitor("65", status: 2, microFinish: 60000000); // Has finish time

        // Act
        var errors = _verifier.VerifyDnfStatus("65", race);

        // Assert
        Assert.Single(errors);
        Assert.Contains("should not have a finish time", errors[0]);
    }

    [Fact]
    public void Passes_when_ReRun_status_and_finished()
    {
        // Arrange
        var race = CreateRaceWithCompetitor("65", status: 1, microFinish: 60000000); // 1 = Finished
        var expected = new Dictionary<string, ExpectedRaceStatus>
        {
            ["65"] = ExpectedRaceStatus.ReRun
        };

        // Act
        var result = _verifier.VerifyStatuses(expected, race);

        // Assert - re-run racer who finished should pass
        Assert.True(result.AllPassed);
        Assert.Equal(1, result.Passed);
        Assert.Equal(0, result.Failed);
    }

    [Fact]
    public void Fails_when_ReRun_expected_but_still_DNF()
    {
        // Arrange
        var race = CreateRaceWithCompetitor("65", status: 2); // 2 = DNF
        var expected = new Dictionary<string, ExpectedRaceStatus>
        {
            ["65"] = ExpectedRaceStatus.ReRun
        };

        // Act
        var result = _verifier.VerifyStatuses(expected, race);

        // Assert - re-run racer still marked as DNF should fail
        Assert.False(result.AllPassed);
        Assert.Equal(0, result.Passed);
        Assert.Equal(1, result.Failed);
        Assert.Contains("Expected ReRun, got DNF", result.Results[0].Error);
    }

    [Fact]
    public void Handles_multiple_statuses_including_ReRun()
    {
        // Arrange
        var race = new Race
        {
            CurrentSex = "M",
            Competitors = new List<Competitor>
            {
                new Competitor { Bib = "1", Time1 = new TimeRecord { Status = 1, MicroFinish = 60000000 } }, // Finished
                new Competitor { Bib = "2", Time1 = new TimeRecord { Status = 2 } }, // DNF
                new Competitor { Bib = "3", Time1 = new TimeRecord { Status = 3 } }, // DNS
                new Competitor { Bib = "4", Time1 = new TimeRecord { Status = 4, MicroFinish = 61000000 } }, // DSQ
                new Competitor { Bib = "5", Time1 = new TimeRecord { Status = 1, MicroFinish = 62000000 } }, // Re-run who finished
            }
        };

        var expected = new Dictionary<string, ExpectedRaceStatus>
        {
            ["1"] = ExpectedRaceStatus.Finished,
            ["2"] = ExpectedRaceStatus.Dnf,
            ["3"] = ExpectedRaceStatus.Dns,
            ["4"] = ExpectedRaceStatus.Dsq,
            ["5"] = ExpectedRaceStatus.ReRun // Re-run should be verified as Finished
        };

        // Act
        var result = _verifier.VerifyStatuses(expected, race);

        // Assert - all should pass
        Assert.True(result.AllPassed);
        Assert.Equal(5, result.Passed);
        Assert.Equal(0, result.Failed);
    }

    private static Race CreateRaceWithCompetitor(string bib, int status, long microFinish = 0)
    {
        return new Race
        {
            CurrentSex = "M",
            Competitors = new List<Competitor>
            {
                new Competitor
                {
                    Bib = bib,
                    Time1 = new TimeRecord
                    {
                        Status = status,
                        MicroFinish = microFinish
                    }
                }
            }
        };
    }
}
