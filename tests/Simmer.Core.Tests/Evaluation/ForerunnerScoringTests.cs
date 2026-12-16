using FluentAssertions;
using Simmer.Core.Evaluation;
using Simmer.Core.NatFIS;

namespace Simmer.Core.Tests.Evaluation;

/// <summary>
/// Integration tests for forerunner scoring using real NatFIS race files.
/// These tests verify that forerunners (F1/FA, F2/FB, F3/FC) are correctly
/// identified as finished and scored properly.
/// </summary>
public class ForerunnerScoringTests
{
    private static readonly string TestDataPath = Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "TestData");

    private readonly NatFISParser _parser = new();
    private readonly ScoringEngine _scoringEngine = new();

    [Fact]
    public void Parse_PracticeRaceWithForerunners_ParsesForerunnerFinishTimes()
    {
        // This test uses a real race file where all forerunners finished
        // but the app was incorrectly marking them as "Missing finish"
        var filePath = Path.Combine(TestDataPath, "Practice_Race_SL_Men.NatFIS");
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Test file not found: {filePath}");
        }

        var race = _parser.Parse(filePath);

        // Should have 3 forerunners + 20 competitors = 23
        race.Competitors.Count.Should().BeGreaterThanOrEqualTo(23);

        // Find forerunners
        var fa = race.Competitors.FirstOrDefault(c => c.Bib == "FA");
        var fb = race.Competitors.FirstOrDefault(c => c.Bib == "FB");
        var fc = race.Competitors.FirstOrDefault(c => c.Bib == "FC");

        // All forerunners should exist
        fa.Should().NotBeNull("FA forerunner should be parsed");
        fb.Should().NotBeNull("FB forerunner should be parsed");
        fc.Should().NotBeNull("FC forerunner should be parsed");

        // All forerunners should have finish times from the TimingLog
        // The bug was that single-digit hour times (7:54:24) weren't being parsed
        fa!.Time1.Should().NotBeNull("FA should have Time1 parsed from TimingLog");
        fa.Time1!.IsFinished.Should().BeTrue("FA should be marked as finished");

        fb!.Time1.Should().NotBeNull("FB should have Time1 parsed from TimingLog");
        fb.Time1!.IsFinished.Should().BeTrue("FB should be marked as finished");

        fc!.Time1.Should().NotBeNull("FC should have Time1 parsed from TimingLog");
        fc.Time1!.IsFinished.Should().BeTrue("FC should be marked as finished");
    }

    [Fact]
    public void Score_PracticeRaceWithForerunners_ForerunnerPositionsCorrect()
    {
        var filePath = Path.Combine(TestDataPath, "Practice_Race_SL_Men.NatFIS");
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Test file not found: {filePath}");
        }

        var race = _parser.Parse(filePath);

        // Get actual finish order from the file
        var actualFinishes = race.Competitors
            .Where(c => c.Time1 != null && c.Time1.IsFinished)
            .OrderBy(c => c.Time1!.MicroFinish)
            .Select(c => c.Bib)
            .ToList();

        // Forerunners should be first in finish order (they finished first chronologically)
        actualFinishes.Should().HaveCountGreaterThanOrEqualTo(3);
        actualFinishes[0].Should().Be("FA", "FA finished first");
        actualFinishes[1].Should().Be("FB", "FB finished second");
        actualFinishes[2].Should().Be("FC", "FC finished third");

        // Bib 1 should be 4th (after the 3 forerunners)
        var bib1Index = actualFinishes.IndexOf("1");
        bib1Index.Should().Be(3, "Bib 1 should be 4th after 3 forerunners");
    }

    [Fact]
    public void Score_PracticeRaceWithForerunners_NoForerunnerDiscrepancies()
    {
        var filePath = Path.Combine(TestDataPath, "Practice_Race_SL_Men.NatFIS");
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Test file not found: {filePath}");
        }

        var race = _parser.Parse(filePath);

        // Get actual finish order
        var actualFinishes = race.Competitors
            .Where(c => c.Time1 != null && c.Time1.IsFinished)
            .OrderBy(c => c.Time1!.MicroFinish)
            .Select(c => c.Bib)
            .ToList();

        // Simulate what the expected finish order would be if simulation ran perfectly
        // Based on the TimingLog, the expected order is:
        // FA, FB, FC, 1, 2, 5, 6, 7, 8, 9, 10, 12, 13, 14, 15, 18, 19
        // (3, 4 are DNF, 11, 16, 17 no finish, 20 started but no finish)
        var expectedFinishes = new[] { "FA", "FB", "FC", "1", "2", "5", "6", "7", "8", "9", "10", "12", "13", "14", "15", "18", "19" };

        var result = _scoringEngine.ScoreSimulation(expectedFinishes, actualFinishes);

        // There should be no discrepancies for forerunners
        var forerunnerDiscrepancies = result.Discrepancies
            .Where(d => d.Bib == "F1" || d.Bib == "F2" || d.Bib == "F3" ||
                       d.Bib == "FA" || d.Bib == "FB" || d.Bib == "FC")
            .ToList();

        forerunnerDiscrepancies.Should().BeEmpty(
            "Forerunners should not have any discrepancies when they finished correctly");

        // Verify Bib 1 is NOT marked as wrong position
        var bib1Discrepancy = result.Discrepancies.FirstOrDefault(d => d.Bib == "1");
        bib1Discrepancy.Should().BeNull(
            "Bib 1 should be in correct position #4 (after 3 forerunners)");
    }

    [Fact]
    public void Score_PracticeRaceWithForerunners_PerfectScoreWhenAllMatch()
    {
        var filePath = Path.Combine(TestDataPath, "Practice_Race_SL_Men.NatFIS");
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Test file not found: {filePath}");
        }

        var race = _parser.Parse(filePath);

        // Get actual finish order
        var actualFinishes = race.Competitors
            .Where(c => c.Time1 != null && c.Time1.IsFinished)
            .OrderBy(c => c.Time1!.MicroFinish)
            .Select(c => c.Bib)
            .ToList();

        // Use actual as expected (simulating perfect run)
        var result = _scoringEngine.ScoreSimulation(actualFinishes, actualFinishes);

        result.Score.Should().Be(100);
        result.IsPerfect.Should().BeTrue();
        result.MissingFinishes.Should().Be(0);
        result.Discrepancies.Should().BeEmpty();
    }
}
