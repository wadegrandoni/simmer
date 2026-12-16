using Simmer.Core.NatFIS;
using Simmer.Core.NatFIS.Models;
using Simmer.Core.Simulation;
using Simmer.Core.Timing;

namespace Simmer.Core.Evaluation;

/// <summary>
/// Provides real-time scoring by comparing the simulation log against
/// incrementally updated race files.
/// </summary>
public class RealTimeScorer
{
    private readonly NatFISParser _parser;
    private readonly ScoringEngine _scoringEngine;
    private readonly SimulationLog _simulationLog;
    private readonly bool _skipForerunners;
    private int _lastKnownFinishCount;

    /// <summary>
    /// Raised when the score has been updated after a file change.
    /// </summary>
    public event EventHandler<RealTimeScoringEventArgs>? ScoreUpdated;

    public RealTimeScorer(NatFISParser parser, ScoringEngine scoringEngine, SimulationLog simulationLog, bool skipForerunners = false)
    {
        _parser = parser;
        _scoringEngine = scoringEngine;
        _simulationLog = simulationLog;
        _skipForerunners = skipForerunners;
        _lastKnownFinishCount = 0;
    }

    /// <summary>
    /// Updates the score from file content (called when file watcher detects change).
    /// </summary>
    /// <param name="fileContent">The XML content of the NatFIS file.</param>
    /// <param name="fileLastWriteTime">The file's last write time, used to filter expected results.</param>
    /// <returns>The updated evaluation result.</returns>
    public EvaluationResult UpdateFromContent(string fileContent, DateTime? fileLastWriteTime = null)
    {
        var race = _parser.ParseFromString(fileContent);
        return UpdateFromRace(race, fileLastWriteTime);
    }

    /// <summary>
    /// Updates the score from a parsed Race object.
    /// </summary>
    /// <param name="race">The parsed race object.</param>
    /// <param name="fileLastWriteTime">The file's last write time, used to filter expected results.</param>
    public EvaluationResult UpdateFromRace(Race race, DateTime? fileLastWriteTime = null)
    {
        // Get expected finish order from simulation log
        // No delay heuristic needed - we force Split Second to save before reading
        var expectedFinishes = _simulationLog.GetExpectedFinishOrder().ToList();

        // Get actual finish order from the race file
        var actualQuery = race.Competitors
            .Where(c => c.Time1 != null && c.Time1.IsFinished);

        // Filter out forerunners if configured to skip them
        if (_skipForerunners)
        {
            actualQuery = actualQuery.Where(c => !new Bib(c.Bib).IsForerunner);
        }

        var actualFinishes = actualQuery
            .OrderBy(c => c.Time1!.MicroFinish)
            .Select(c => c.Bib)
            .ToList();

        // Calculate the full evaluation
        var result = _scoringEngine.ScoreSimulation(expectedFinishes, actualFinishes);

        // Determine new finishes since last update
        var newFinishCount = actualFinishes.Count - _lastKnownFinishCount;
        var newFinishes = newFinishCount > 0
            ? actualFinishes.Skip(_lastKnownFinishCount).ToList()
            : new List<string>();

        _lastKnownFinishCount = actualFinishes.Count;

        // Raise the event with results
        ScoreUpdated?.Invoke(this, new RealTimeScoringEventArgs
        {
            Result = result,
            NewFinishes = newFinishes,
            TotalExpectedFinishes = expectedFinishes.Count,
            TotalRecordedFinishes = actualFinishes.Count,
            Timestamp = DateTime.Now
        });

        return result;
    }

    /// <summary>
    /// Scores the finished race: has Split Second save, then reads the file and scores it against every
    /// expected finish. Always scores, even if the file has not changed since the last live update, because
    /// an unchanged file is what a missed final finish looks like.
    /// </summary>
    /// <param name="filePath">The race file Split Second is saving to.</param>
    /// <param name="timingProvider">Provider to send the save keystroke.</param>
    /// <param name="saveDelayMs">How long to give Split Second to write the file.</param>
    public async Task<EvaluationResult> ScoreFinalAsync(string filePath, ITimingProvider timingProvider, int saveDelayMs = 1000)
    {
        // If the save cannot be sent (e.g. the timing window was closed), score what is already on disk.
        // Off the caller's thread, since sending can wait for push-to-talk to be released.
        if (await Task.Run(timingProvider.SendSaveKeystroke))
        {
            await Task.Delay(saveDelayMs);
        }

        string content;
        using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new StreamReader(stream))
        {
            content = await reader.ReadToEndAsync();
        }

        return UpdateFromContent(content, File.GetLastWriteTime(filePath));
    }

    /// <summary>
    /// Resets the scorer state (call when starting a new simulation).
    /// </summary>
    public void Reset()
    {
        _lastKnownFinishCount = 0;
    }
}

/// <summary>
/// Event args for real-time scoring updates.
/// </summary>
public class RealTimeScoringEventArgs : EventArgs
{
    /// <summary>
    /// The full evaluation result.
    /// </summary>
    public required EvaluationResult Result { get; init; }

    /// <summary>
    /// Bibs that finished since the last update.
    /// </summary>
    public required List<string> NewFinishes { get; init; }

    /// <summary>
    /// Total number of expected finishes from the simulation.
    /// </summary>
    public int TotalExpectedFinishes { get; init; }

    /// <summary>
    /// Total number of finishes recorded in Split Second so far.
    /// </summary>
    public int TotalRecordedFinishes { get; init; }

    /// <summary>
    /// When this update occurred.
    /// </summary>
    public DateTime Timestamp { get; init; }
}
