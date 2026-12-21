using System.Diagnostics;
using FluentAssertions;
using Moq;
using Simmer.Core.Evaluation;
using Simmer.Core.NatFIS;
using Simmer.Core.Simulation;
using Simmer.Core.Speech;
using Simmer.Core.Timing;
using Simmer.SplitSecond.Tests.Driver;
using Xunit.Abstractions;

namespace Simmer.SplitSecond.Tests;

/// <summary>
/// Checks everything simmer relies on in Split Second, using simmer's real classes against the real app.
/// </summary>
[Collection(SplitSecondCollection.Name)]
public sealed class SplitSecondTests(SplitSecondSession session, ITestOutputHelper output)
{
    private const string AccentedName = "STUHEC, Žan";

    private readonly NatFISGenerator _generator = new();
    private readonly NatFISParser _parser = new();
    private readonly KeystrokeTimingProvider _timing = new();

    private SplitSecondDriver App => session.Driver;

    [SplitSecondFact]
    public void SaveMenu_StillUsesCtrlAltS()
    {
        output.WriteLine($"Split Second {App.Version}");
        App.FileMenuCaptions.Should().Contain("Save\tCtrl+Alt+S", "KeystrokeTimingProvider.SendSaveKeystroke sends Ctrl+Alt+S");
    }

    [SplitSecondFact]
    public void GeneratedRace_OpensWithAllCompetitors()
    {
        var path = session.NewRacePath("generated");
        _generator.SaveToFile(_generator.GenerateRace("E2E", "SL", "Men", 25), path);

        App.OpenRace(path);

        // The count matters as much as the lack of an error: some layouts load but drop every competitor.
        App.CompetitorCount.Should().Be(25);
    }

    [SplitSecondFact]
    public void TimingWindow_IsOnlyDetectedWhileOpen()
    {
        OpenRace("detect", racers: 3);
        _timing.IsTargetWindowAvailable().Should().BeFalse("only the main window is open");

        App.OpenFirstRunTiming();
        _timing.IsTargetWindowAvailable().Should().BeTrue();
        _timing.GetTargetWindowTitle().Should().Contain("simmer_e2e_").And.Contain("1st RUN");
        Simmer.Core.Interop.SplitSecondSettings.TryLoad()!.TimerConfigured.Should().BeFalse(
            "the harness clears the timer, in the data folder Split Second really uses");

        App.CloseTiming();
        _timing.IsTargetWindowAvailable().Should().BeFalse("the timing window was closed");
    }

    [SplitSecondFact]
    public void PulsesAndSave_ReachTheRaceFile()
    {
        var path = OpenRace("pulses", racers: 3, forerunners: false);
        App.OpenFirstRunTiming();

        App.KeyInStartBib("1");
        output.WriteLine($"Bib 1 in the start: {App.Screenshot("bib-1-in-start")}");
        _timing.SendStartPulse().Should().BeTrue();
        Thread.Sleep(3000);
        _timing.SendFinishPulse().Should().BeTrue();
        App.WaitFor(() => App.TimedCount == 1, TimeSpan.FromSeconds(5), "F11/F12 to give bib 1 a time");
        output.WriteLine($"Timing window after one run: {App.Screenshot("one-finish")}");

        // Let any autosave settle so that the next write can only come from the keystroke.
        Thread.Sleep(2000);
        var before = File.GetLastWriteTimeUtc(path);
        _timing.SendSaveKeystroke().Should().BeTrue();
        App.WaitFor(() => File.GetLastWriteTimeUtc(path) > before, TimeSpan.FromSeconds(5), "Ctrl+Alt+S to save the race");
        Thread.Sleep(500);

        var race = _parser.Parse(path);
        var bib1 = race.Competitors.Single(c => c.Bib == "1");
        bib1.Name.Should().Be(AccentedName);
        bib1.Time1.Should().NotBeNull();
        bib1.Time1!.IsFinished.Should().BeTrue();
        (bib1.Time1.MicroFinish - bib1.Time1.MicroStart).Should().BeInRange(2_500_000, 5_000_000, "the run took about 3 seconds");
        race.Competitors.Where(c => c.Bib != "1").Should().OnlyContain(c => c.Time1 == null || !c.Time1.IsFinished);
    }

    [SplitSecondFact]
    public async Task SimulatedRace_ScoresPerfectly()
    {
        var path = OpenRace("simulated", racers: 4);
        App.OpenFirstRunTiming();
        var clock = Stopwatch.StartNew();

        // 10x speed: runs take about 4.5s with starts about 3s apart.
        var config = new RaceConfiguration
        {
            RaceName = "E2E", RaceType = "SL", Gender = "Men", CompetitorCount = 4,
            SimulationSpeed = 10, UseExplicitGoCommand = true, ShowCountdownTimer = false
        };
        using var simulator = new RaceSimulator(Mock.Of<IRaceSpeechService>(), _timing, config);
        simulator.InitializeFromRace(_parser.Parse(path));
        // Play the operator: once the last forerunner is away, key in bib 1.
        var keyedIn = false;
        simulator.StateChanged += (_, e) =>
        {
            if (keyedIn || e.CurrentBibInGate != "1") return;
            keyedIn = true;
            App.KeyInStartBib("1");
        };
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await simulator.RunAsync(timeout.Token);
        output.WriteLine($"Simulated {simulator.Skiers.Count} starts in {clock.Elapsed.TotalSeconds:0}s: {App.Screenshot("simulated")}");

        // The same final scoring the app does when a race ends.
        var scorer = new RealTimeScorer(_parser, new ScoringEngine(), simulator.Log);
        var final = await scorer.ScoreFinalAsync(path, _timing);
        output.WriteLine(final.GetSummary());
        final.Discrepancies.Should().BeEmpty();
        final.CorrectBibs.Should().Be(7, "3 forerunners and 4 racers were simulated");

        // The live file watcher must be able to read the saved file too.
        EvaluationResult? result = null;
        string? error = null;
        using var watcher = new RaceFileWatcher(path);
        watcher.FileChanged += (_, e) => result = scorer.UpdateFromContent(e.Content, e.FileLastWriteTime);
        watcher.Error += (_, e) => error = e;
        watcher.TriggerRead();

        error.Should().BeNull();
        result.Should().NotBeNull();
        result!.CorrectBibs.Should().Be(7);
    }

    private string OpenRace(string label, int racers, bool forerunners = true)
    {
        var path = session.NewRacePath(label);
        var race = _generator.GenerateRace("E2E", "SL", "Men", racers, forerunners);
        // Generated names are random. Always include an accent, since Split Second saves those differently.
        race.Competitors.Single(c => c.Bib == "1").Name = AccentedName;
        _generator.SaveToFile(race, path);
        App.OpenRace(path);
        App.CompetitorCount.Should().Be(racers);
        return path;
    }
}
