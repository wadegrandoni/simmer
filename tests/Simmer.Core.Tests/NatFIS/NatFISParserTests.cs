using FluentAssertions;
using Simmer.Core.NatFIS;

namespace Simmer.Core.Tests.NatFIS;

public class NatFISParserTests
{
    private readonly NatFISParser _parser = new();
    /// <summary>
    /// Split Second 27.02 declares UTF-8 but saves in Windows-1252; earlier versions wrote real UTF-8.
    /// </summary>
    [Theory]
    [InlineData(1252)]
    [InlineData(65001)]
    public void Parse_AccentedNames_ReadsEitherEncoding(int codePage)
    {
        var encoding = codePage == 65001
            ? new System.Text.UTF8Encoding(false)
            : System.Text.CodePagesEncodingProvider.Instance.GetEncoding(codePage)!;
        var xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <SST_USSA_FIS_Race><CurrentSex>Men</CurrentSex><Men><Comp><Bib>1</Bib><Name>STUHEC, Žan</Name></Comp></Men></SST_USSA_FIS_Race>
            """;
        var file = Path.GetTempFileName();

        try
        {
            File.WriteAllBytes(file, encoding.GetBytes(xml));
            _parser.Parse(file).Competitors.Single().Name.Should().Be("STUHEC, Žan");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ParseFromString_ValidXml_ParsesCorrectly()
    {
        var xml = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<SST_USSA_FIS_Race>
  <CurrentSex>Men</CurrentSex>
  <Men>
    <NumberComps>2</NumberComps>
    <Header>
      <RaceName>Test Race</RaceName>
      <RaceType>2</RaceType>
      <NumRuns>2</NumRuns>
    </Header>
    <Comp>
      <Bib>1</Bib>
      <Name>TEST, Racer</Name>
      <StartNumber>1</StartNumber>
    </Comp>
    <Comp>
      <Bib>2</Bib>
      <Name>ANOTHER, Racer</Name>
      <StartNumber>2</StartNumber>
    </Comp>
  </Men>
  <Women>
    <NumberComps>0</NumberComps>
  </Women>
  <TimingLog>
  </TimingLog>
</SST_USSA_FIS_Race>";

        var race = _parser.ParseFromString(xml);

        race.CurrentSex.Should().Be("Men");
        race.Competitors.Should().HaveCount(2);
        race.Header!.RaceName.Should().Be("Test Race");
        race.Header.RaceType.Should().Be(2);
    }

    [Fact]
    public void ParseFromString_WithTimeRecords_ParsesTimesCorrectly()
    {
        var xml = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<SST_USSA_FIS_Race>
  <CurrentSex>Men</CurrentSex>
  <Men>
    <NumberComps>1</NumberComps>
    <Header>
      <RaceName>Test Race</RaceName>
      <RaceType>2</RaceType>
    </Header>
    <Comp>
      <Bib>1</Bib>
      <Name>TEST, Racer</Name>
      <StartNumber>1</StartNumber>
      <Time1>
        <Status>1</Status>
        <MicroStart>34817526100</MicroStart>
        <MicroFinish>34859769500</MicroFinish>
        <MicroElapsed>422434000</MicroElapsed>
      </Time1>
    </Comp>
  </Men>
  <TimingLog>
    <Log>Bib 1    start assigned  9:40:17.526100 run 1</Log>
    <Log>Bib 1    finish assigned  9:40:59.769500 run 1</Log>
  </TimingLog>
</SST_USSA_FIS_Race>";

        var race = _parser.ParseFromString(xml);

        var comp = race.Competitors.First();
        comp.Time1.Should().NotBeNull();
        comp.Time1!.Status.Should().Be(1);
        comp.Time1.IsFinished.Should().BeTrue();
        comp.Time1.MicroStart.Should().Be(34817526100);
        comp.Time1.MicroFinish.Should().Be(34859769500);
        race.TimingLog.Should().HaveCount(2);
    }

    [Fact]
    public void Parse_InvalidRootElement_ThrowsException()
    {
        var xml = @"<?xml version=""1.0""?><InvalidRoot></InvalidRoot>";

        var act = () => _parser.ParseFromString(xml);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*SST_USSA_FIS_Race*");
    }

    [Fact]
    public void ParseFromString_WithForerunners_ParsesForerunners()
    {
        var xml = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<SST_USSA_FIS_Race>
  <CurrentSex>Men</CurrentSex>
  <Men>
    <NumberComps>2</NumberComps>
    <Header>
      <RaceName>Test Race</RaceName>
      <RaceType>2</RaceType>
    </Header>
    <RunData1>
      <Forunner1>
        <Name>FORERUNNER, One</Name>
      </Forunner1>
      <Forunner2>
        <Name>FORERUNNER, Two</Name>
      </Forunner2>
      <Forunner3>
        <Name>FORERUNNER, Three</Name>
      </Forunner3>
      <StartTime>35100</StartTime>
    </RunData1>
    <Comp>
      <Bib>1</Bib>
      <Name>RACER, One</Name>
      <StartNumber>1</StartNumber>
    </Comp>
    <Comp>
      <Bib>2</Bib>
      <Name>RACER, Two</Name>
      <StartNumber>2</StartNumber>
    </Comp>
  </Men>
  <TimingLog>
  </TimingLog>
</SST_USSA_FIS_Race>";

        var race = _parser.ParseFromString(xml);

        // Should have 3 forerunners + 2 regular competitors = 5
        race.Competitors.Should().HaveCount(5);

        // Forerunners should come first
        var forerunners = race.Competitors.Where(c => c.Bib.StartsWith("F")).ToList();
        forerunners.Should().HaveCount(3);
        forerunners.Select(c => c.Bib).Should().BeEquivalentTo(new[] { "FA", "FB", "FC" });
        forerunners.Select(c => c.Name).Should().BeEquivalentTo(new[] {
            "FORERUNNER, One",
            "FORERUNNER, Two",
            "FORERUNNER, Three"
        });

        // Forerunners have negative start numbers, ordered so FA sorts first (FA=-3, FB=-2, FC=-1)
        forerunners.Single(c => c.Bib == "FA").StartNumber.Should().Be(-3);
        forerunners.Single(c => c.Bib == "FB").StartNumber.Should().Be(-2);
        forerunners.Single(c => c.Bib == "FC").StartNumber.Should().Be(-1);

        // First competitor in list should be FA
        race.Competitors.First().Bib.Should().Be("FA");
    }

    [Fact]
    public void ParseFromString_WithPartialForerunners_ParsesOnlyPresent()
    {
        var xml = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<SST_USSA_FIS_Race>
  <CurrentSex>Men</CurrentSex>
  <Men>
    <NumberComps>1</NumberComps>
    <Header>
      <RaceName>Test Race</RaceName>
      <RaceType>2</RaceType>
    </Header>
    <RunData1>
      <Forunner1>
        <Name>ONLY, Forerunner</Name>
      </Forunner1>
      <StartTime>35100</StartTime>
    </RunData1>
    <Comp>
      <Bib>1</Bib>
      <Name>RACER, One</Name>
      <StartNumber>1</StartNumber>
    </Comp>
  </Men>
  <TimingLog>
  </TimingLog>
</SST_USSA_FIS_Race>";

        var race = _parser.ParseFromString(xml);

        // Should have 1 forerunner + 1 regular = 2
        race.Competitors.Should().HaveCount(2);

        var forerunners = race.Competitors.Where(c => c.Bib.StartsWith("F")).ToList();
        forerunners.Should().HaveCount(1);
        forerunners.First().Bib.Should().Be("FA");
        forerunners.First().Name.Should().Be("ONLY, Forerunner");
    }

    [Fact]
    public void ParseFromString_WithForerunnerFinishTimes_SingleDigitHour_ParsesTimesCorrectly()
    {
        // This tests the bug where single-digit hours (7:54:24) weren't being parsed
        // because the regex expected 2-digit hours (07:54:24)
        var xml = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<SST_USSA_FIS_Race>
  <CurrentSex>Men</CurrentSex>
  <Men>
    <NumberComps>1</NumberComps>
    <Header>
      <RaceName>Test Race</RaceName>
      <RaceType>2</RaceType>
    </Header>
    <RunData1>
      <Forunner1>
        <Name>FORERUNNER, Alpha</Name>
      </Forunner1>
      <Forunner2>
        <Name>FORERUNNER, Beta</Name>
      </Forunner2>
      <StartTime>35100</StartTime>
    </RunData1>
    <Comp>
      <Bib>1</Bib>
      <Name>RACER, One</Name>
      <StartNumber>1</StartNumber>
    </Comp>
  </Men>
  <TimingLog>
    <Log>Bib FA   finish assigned  7:54:24.000000 run 1</Log>
    <Log>Bib FB   finish assigned  7:55:15.000000 run 1</Log>
  </TimingLog>
</SST_USSA_FIS_Race>";

        var race = _parser.ParseFromString(xml);

        var fa = race.Competitors.Single(c => c.Bib == "FA");
        var fb = race.Competitors.Single(c => c.Bib == "FB");

        // Both forerunners should have finish times parsed from single-digit hour format
        fa.Time1.Should().NotBeNull("FA should have Time1 parsed from TimingLog");
        fa.Time1!.IsFinished.Should().BeTrue("FA should be marked as finished");
        fa.Time1.MicroFinish.Should().BeGreaterThan(0);

        fb.Time1.Should().NotBeNull("FB should have Time1 parsed from TimingLog");
        fb.Time1!.IsFinished.Should().BeTrue("FB should be marked as finished");
        fb.Time1.MicroFinish.Should().BeGreaterThan(0);

        // FA finished before FB (7:54:24 < 7:55:15)
        fa.Time1.MicroFinish.Should().BeLessThan(fb.Time1.MicroFinish);
    }

    [Fact]
    public void ParseFromString_WithForerunnerFinishTimes_DoubleDigitHour_ParsesTimesCorrectly()
    {
        // Ensure double-digit hours (like 10:00:00 or 16:00:00) still work
        var xml = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<SST_USSA_FIS_Race>
  <CurrentSex>Men</CurrentSex>
  <Men>
    <NumberComps>1</NumberComps>
    <Header>
      <RaceName>Test Race</RaceName>
      <RaceType>2</RaceType>
    </Header>
    <RunData1>
      <Forunner1>
        <Name>FORERUNNER, Alpha</Name>
      </Forunner1>
      <StartTime>35100</StartTime>
    </RunData1>
    <Comp>
      <Bib>1</Bib>
      <Name>RACER, One</Name>
      <StartNumber>1</StartNumber>
    </Comp>
  </Men>
  <TimingLog>
    <Log>Bib FA   finish assigned  16:15:06.123456 run 1</Log>
  </TimingLog>
</SST_USSA_FIS_Race>";

        var race = _parser.ParseFromString(xml);

        var fa = race.Competitors.Single(c => c.Bib == "FA");

        fa.Time1.Should().NotBeNull("FA should have Time1 parsed from TimingLog");
        fa.Time1!.IsFinished.Should().BeTrue("FA should be marked as finished");

        // 16:15:06.123456 = 16*3600 + 15*60 + 6 = 58506 seconds = 58506123456 microseconds
        var expectedMicros = ((16 * 3600L + 15 * 60L + 6) * 1_000_000L) + 123456;
        fa.Time1.MicroFinish.Should().Be(expectedMicros);
    }
}
