using FluentAssertions;
using Simmer.Core.NatFIS;
using Simmer.Core.NatFIS.Models;

namespace Simmer.Core.Tests.NatFIS;

public class NatFISGeneratorTests
{
    private readonly NatFISGenerator _generator = new();
    private readonly NatFISParser _parser = new();

    [Fact]
    public void GenerateRace_CreatesCorrectNumberOfCompetitors()
    {
        var race = _generator.GenerateRace("Test Race", "SL", "Men", 10, includeForerunners: false);

        race.Competitors.Should().HaveCount(10);
    }

    [Fact]
    public void GenerateRace_AssignsBibsCorrectly()
    {
        var race = _generator.GenerateRace("Test Race", "SL", "Men", 5, includeForerunners: false);

        race.Competitors.Select(c => c.Bib).Should().BeEquivalentTo(new[] { "1", "2", "3", "4", "5" });
    }

    [Fact]
    public void GenerateRace_SetsHeaderCorrectly()
    {
        var race = _generator.GenerateRace("My Test Race", "GS", "Women", 10, includeForerunners: false);

        race.Header.Should().NotBeNull();
        race.Header!.RaceName.Should().Be("My Test Race");
        race.Header.RaceType.Should().Be(3); // GS
        race.CurrentSex.Should().Be("Women");
    }

    [Fact]
    public void GenerateRace_SlalomHasTwoRuns()
    {
        var race = _generator.GenerateRace("Test Race", "SL", "Men", 5, includeForerunners: false);

        race.Header!.NumRuns.Should().Be(2);
    }

    [Fact]
    public void GenerateRace_SuperGHasOneRun()
    {
        var race = _generator.GenerateRace("Test Race", "SG", "Men", 5, includeForerunners: false);

        race.Header!.NumRuns.Should().Be(1);
    }

    [Fact]
    public void GenerateXml_ProducesValidXml()
    {
        var race = _generator.GenerateRace("Test Race", "SL", "Men", 5, includeForerunners: false);

        var xml = _generator.GenerateXml(race);

        xml.Should().Contain("SST_USSA_FIS_Race");
        xml.Should().Contain("<CurrentSex>Men</CurrentSex>");
        xml.Should().Contain("<NumberComps>5</NumberComps>");
    }

    [Fact]
    public void GenerateXml_RoundTrip_ParsesBackCorrectly()
    {
        var originalRace = _generator.GenerateRace("Round Trip Test", "GS", "Women", 15, includeForerunners: false);

        var xml = _generator.GenerateXml(originalRace);
        var parsedRace = _parser.ParseFromString(xml);

        parsedRace.CurrentSex.Should().Be(originalRace.CurrentSex);
        parsedRace.Competitors.Should().HaveCount(originalRace.Competitors.Count);
        parsedRace.Header!.RaceName.Should().Be(originalRace.Header!.RaceName);
        parsedRace.Header.RaceType.Should().Be(originalRace.Header.RaceType);
    }

    /// <summary>
    /// Split Second reads race files line by line. It rejects comments and self-closing tags, and drops
    /// every competitor if an empty section is opened and closed on one line.
    /// </summary>
    [Fact]
    public void SaveToFile_UsesOnlyXmlThatSplitSecondCanRead()
    {
        var race = _generator.GenerateRace("Test", "SL", "Men", 3);
        race.Competitors.Last().Name = null;
        var tempFile = Path.GetTempFileName();

        try
        {
            _generator.SaveToFile(race, tempFile);
            var lines = File.ReadAllLines(tempFile).Select(l => l.Trim()).ToList();

            lines.Should().NotContain(l => l.Contains("<!--"));
            lines.Should().NotContain(l => l.EndsWith("/>"));
            lines.Should().Contain("<Officials>").And.Contain("</Officials>");
            lines.Should().Contain("<TimingLog>").And.Contain("</TimingLog>");
            lines.Should().Contain("<Name></Name>", "empty values, unlike sections, stay on one line");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void SaveToFile_CreatesFile()
    {
        var tempFile = Path.GetTempFileName() + ".NatFIS";
        try
        {
            var race = _generator.GenerateRace("File Test", "SL", "Men", 5, includeForerunners: false);

            _generator.SaveToFile(race, tempFile);

            File.Exists(tempFile).Should().BeTrue();
            var content = File.ReadAllText(tempFile);
            content.Should().Contain("SST_USSA_FIS_Race");
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    [Fact]
    public void SaveToFile_RoundTrip_ParsesCorrectly()
    {
        var tempFile = Path.GetTempFileName() + ".NatFIS";
        try
        {
            var originalRace = _generator.GenerateRace("File Round Trip", "DH", "Men", 20, includeForerunners: false);

            _generator.SaveToFile(originalRace, tempFile);
            var parsedRace = _parser.Parse(tempFile);

            parsedRace.Competitors.Should().HaveCount(20);
            parsedRace.Header!.RaceName.Should().Be("File Round Trip");
            parsedRace.Header.RaceType.Should().Be(1); // DH
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    [Theory]
    [InlineData("DH", 1)]
    [InlineData("SL", 2)]
    [InlineData("GS", 3)]
    [InlineData("SG", 4)]
    [InlineData("AC", 5)]
    public void GenerateRace_MapsRaceTypeCorrectly(string raceType, int expectedCode)
    {
        var race = _generator.GenerateRace("Test", raceType, "Men", 1, includeForerunners: false);

        race.Header!.RaceType.Should().Be(expectedCode);
    }

    [Fact]
    public void GenerateRace_CompetitorsHaveNames()
    {
        var race = _generator.GenerateRace("Test Race", "SL", "Men", 30, includeForerunners: false);

        // All competitors should have non-empty names
        race.Competitors.Should().OnlyContain(c => !string.IsNullOrEmpty(c.Name));
        // Names should be in "LASTNAME, Firstname" format
        race.Competitors.Should().OnlyContain(c => c.Name!.Contains(','));
    }

    [Fact]
    public void GenerateRace_WithForerunners_IncludesThreeForerunners()
    {
        var race = _generator.GenerateRace("Test Race", "SL", "Men", 5, includeForerunners: true);

        // Should have 5 regular + 3 forerunners
        race.Competitors.Should().HaveCount(8);
    }

    [Fact]
    public void GenerateRace_WithForerunners_ForerunnerBibsAreCorrect()
    {
        var race = _generator.GenerateRace("Test Race", "SL", "Men", 5, includeForerunners: true);

        var forerunners = race.Competitors.Where(c => c.Bib.StartsWith("F")).ToList();

        forerunners.Should().HaveCount(3);
        forerunners.Select(c => c.Bib).Should().BeEquivalentTo(new[] { "FA", "FB", "FC" });
    }

    [Fact]
    public void GenerateRace_WithForerunners_ForerunnerStartNumbersAreNegative()
    {
        var race = _generator.GenerateRace("Test Race", "SL", "Men", 5, includeForerunners: true);

        var forerunners = race.Competitors.Where(c => c.Bib.StartsWith("F")).ToList();

        forerunners.Select(c => c.StartNumber).Should().BeEquivalentTo(new[] { -3, -2, -1 });
    }

    [Fact]
    public void GenerateRace_WithForerunners_ForerunnersComeFirst()
    {
        var race = _generator.GenerateRace("Test Race", "SL", "Men", 5, includeForerunners: true);

        var bibs = race.Competitors.Select(c => c.Bib).ToList();

        // First 3 should be forerunners
        bibs.Take(3).Should().BeEquivalentTo(new[] { "FA", "FB", "FC" });
        // Rest should be regular bibs
        bibs.Skip(3).Should().BeEquivalentTo(new[] { "1", "2", "3", "4", "5" });
    }

    [Fact]
    public void GenerateRace_WithForerunners_ForerunnerHaveNames()
    {
        var race = _generator.GenerateRace("Test Race", "SL", "Men", 5, includeForerunners: true);

        var forerunners = race.Competitors.Where(c => c.Bib.StartsWith("F")).ToList();

        forerunners.Should().HaveCount(3);
        forerunners.Should().OnlyContain(c => !string.IsNullOrEmpty(c.Name));
        forerunners.Should().OnlyContain(c => c.Name!.Contains(','));
    }

    [Fact]
    public void GenerateRace_WithoutForerunners_ExcludesForerunners()
    {
        var race = _generator.GenerateRace("Test Race", "SL", "Men", 5, includeForerunners: false);

        race.Competitors.Should().HaveCount(5);
        race.Competitors.Should().NotContain(c => c.Bib.StartsWith("F"));
    }

    [Fact]
    public void GenerateSuggestedFileName_HasCorrectExtension()
    {
        var fileName = NatFISGenerator.GenerateSuggestedFileName("Test Race", "SL", "Men");

        fileName.Should().EndWith(".NatFIS");
    }

    [Fact]
    public void GenerateSuggestedFileName_ReplacesSpacesWithUnderscores()
    {
        var fileName = NatFISGenerator.GenerateSuggestedFileName("My Test Race", "GS", "Women");

        fileName.Should().NotContain(" ");
        fileName.Should().StartWith("My_Test_Race_");
    }

    [Fact]
    public void GenerateSuggestedFileName_IncludesRaceTypeAndGender()
    {
        var fileName = NatFISGenerator.GenerateSuggestedFileName("Race", "GS", "Women");

        fileName.Should().Contain("GS");
        fileName.Should().Contain("Women");
    }

    [Theory]
    [InlineData("Practice Race", "SL", "Men", "Practice_Race_SL_Men.NatFIS")]
    [InlineData("My Race", "GS", "Women", "My_Race_GS_Women.NatFIS")]
    [InlineData("Test", "DH", "Men", "Test_DH_Men.NatFIS")]
    public void GenerateSuggestedFileName_GeneratesExpectedFormat(string raceName, string raceType, string gender, string expected)
    {
        var fileName = NatFISGenerator.GenerateSuggestedFileName(raceName, raceType, gender);

        fileName.Should().Be(expected);
    }
}
