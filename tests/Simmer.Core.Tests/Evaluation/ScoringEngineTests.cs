using FluentAssertions;
using Simmer.Core.Evaluation;

namespace Simmer.Core.Tests.Evaluation;

public class ScoringEngineTests
{
    private readonly ScoringEngine _engine = new();

    [Fact]
    public void ScoreSimulation_PerfectMatch_Returns100Percent()
    {
        var expected = new[] { "1", "2", "3", "4", "5" };
        var actual = new[] { "1", "2", "3", "4", "5" };

        var result = _engine.ScoreSimulation(expected, actual);

        result.Score.Should().Be(100);
        result.Grade.Should().Be("A+");
        result.IsPerfect.Should().BeTrue();
        result.MissingFinishes.Should().Be(0);
        result.SpuriousTimes.Should().Be(0);
        result.OutOfOrderFinishes.Should().Be(0);
    }

    [Fact]
    public void ScoreSimulation_OneMissing_ReducesScore()
    {
        var expected = new[] { "1", "2", "3", "4", "5" };
        var actual = new[] { "1", "2", "3", "4" };

        var result = _engine.ScoreSimulation(expected, actual);

        result.Score.Should().BeLessThan(100);
        result.MissingFinishes.Should().Be(1);
        result.Discrepancies.Should().Contain(d => d.Bib == "5" && d.Issue == "Missing finish");
    }

    [Fact]
    public void ScoreSimulation_OneSpurious_ReducesScore()
    {
        var expected = new[] { "1", "2", "3", "4" };
        var actual = new[] { "1", "2", "3", "4", "99" };

        var result = _engine.ScoreSimulation(expected, actual);

        result.Score.Should().BeLessThan(100);
        result.SpuriousTimes.Should().Be(1);
        result.Discrepancies.Should().Contain(d => d.Bib == "99" && d.Issue == "Spurious time");
    }

    [Fact]
    public void ScoreSimulation_WrongOrder_ReducesScore()
    {
        var expected = new[] { "1", "2", "3", "4", "5" };
        var actual = new[] { "1", "3", "2", "4", "5" }; // 2 and 3 swapped

        var result = _engine.ScoreSimulation(expected, actual);

        result.Score.Should().BeLessThan(100);
        result.OutOfOrderFinishes.Should().Be(2); // Both 2 and 3 are in wrong positions
    }

    [Fact]
    public void ScoreSimulation_EmptyExpected_Returns100()
    {
        var expected = Array.Empty<string>();
        var actual = Array.Empty<string>();

        var result = _engine.ScoreSimulation(expected, actual);

        result.Score.Should().Be(100);
    }

    [Fact]
    public void ScoreSimulation_AllMissing_ReturnsZero()
    {
        var expected = new[] { "1", "2", "3", "4", "5" };
        var actual = Array.Empty<string>();

        var result = _engine.ScoreSimulation(expected, actual);

        result.Score.Should().Be(0);
        result.MissingFinishes.Should().Be(5);
        result.Grade.Should().Be("F");
    }

    [Fact]
    public void ScoreSimulation_ComplexScenario_CalculatesCorrectly()
    {
        var expected = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10" };
        var actual = new[] { "1", "2", "4", "3", "5", "6", "7", "8", "99" }; // Missing 9, 10. Spurious 99. 3/4 swapped

        var result = _engine.ScoreSimulation(expected, actual);

        result.MissingFinishes.Should().Be(2); // 9, 10
        result.SpuriousTimes.Should().Be(1); // 99
        result.OutOfOrderFinishes.Should().Be(2); // 3, 4
        result.CorrectBibs.Should().Be(6); // 1, 2, 5, 6, 7, 8
    }

    [Fact]
    public void GetGrade_PerfectScoreReturnsAPlus()
    {
        // Create a result where we can verify the grade
        var expected = Enumerable.Range(1, 100).Select(i => i.ToString()).ToArray();
        var actual = expected.ToArray();

        var result = _engine.ScoreSimulation(expected, actual);

        // Perfect score should be A+
        result.Grade.Should().Be("A+");
    }
}
