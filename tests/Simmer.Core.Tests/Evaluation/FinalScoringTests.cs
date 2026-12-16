using FluentAssertions;
using Moq;
using Simmer.Core.Evaluation;
using Simmer.Core.NatFIS;
using Simmer.Core.NatFIS.Models;
using Simmer.Core.Simulation;
using Simmer.Core.Timing;

namespace Simmer.Core.Tests.Evaluation;

public sealed class FinalScoringTests : IDisposable
{
    private readonly string _file = Path.GetTempFileName();
    private readonly SimulationLog _log = new();
    private readonly RealTimeScorer _scorer;

    public FinalScoringTests()
    {
        _scorer = new RealTimeScorer(new NatFISParser(), new ScoringEngine(), _log);
    }

    public void Dispose() => File.Delete(_file);

    [Fact]
    public async Task ScoreFinal_IncludesFinishThatOnlyTheLastSaveWrites()
    {
        WriteRace("1");
        ExpectFinishes("1", "2");
        var timing = new Mock<ITimingProvider>();
        timing.Setup(t => t.SendSaveKeystroke()).Returns(true).Callback(() => WriteRace("1", "2"));

        var result = await _scorer.ScoreFinalAsync(_file, timing.Object, saveDelayMs: 0);

        result.CorrectBibs.Should().Be(2);
        result.IsPerfect.Should().BeTrue();
    }

    [Fact]
    public async Task ScoreFinal_ReportsMissedLastFinish_WhenFileIsUnchangedSinceLiveScore()
    {
        WriteRace("1");
        ExpectFinishes("1");
        _scorer.UpdateFromContent(File.ReadAllText(_file)).IsPerfect.Should().BeTrue("bib 2 is still on course");

        ExpectFinishes("2"); // finished, but never recorded in Split Second
        var result = await _scorer.ScoreFinalAsync(_file, Mock.Of<ITimingProvider>(t => t.SendSaveKeystroke()), saveDelayMs: 0);

        result.MissingFinishes.Should().Be(1);
        result.Discrepancies.Should().ContainSingle(d => d.Bib == "2");
    }

    [Fact]
    public async Task ScoreFinal_ScoresFileOnDisk_WhenSaveCannotBeSent()
    {
        WriteRace("1");
        ExpectFinishes("1");

        var result = await _scorer.ScoreFinalAsync(_file, Mock.Of<ITimingProvider>(t => !t.SendSaveKeystroke()), saveDelayMs: 0);

        result.IsPerfect.Should().BeTrue();
    }

    private void ExpectFinishes(params string[] bibs)
    {
        foreach (var bib in bibs) _log.LogFinishPulse(new Bib(bib));
    }

    private void WriteRace(params string[] finishedBibs)
    {
        var generator = new NatFISGenerator();
        var race = generator.GenerateRace("Test", "SL", "Men", 2, includeForerunners: false);
        foreach (var bib in finishedBibs)
        {
            race.Competitors.Single(c => c.Bib == bib).Time1 =
                new TimeRecord { Status = TimeRecord.StatusFinished, MicroFinish = int.Parse(bib) * 1_000_000L };
        }
        generator.SaveToFile(race, _file);
    }
}