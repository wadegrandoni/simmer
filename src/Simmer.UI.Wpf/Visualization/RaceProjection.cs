using System;
using System.Collections.Generic;
using System.Linq;
using Simmer.Core.Simulation;

namespace Simmer.UI.Wpf.Visualization;

/// <summary>
/// Converts simulation events into visualization frames.
/// Maintains per-racer timelines and produces RaceVizFrame snapshots for rendering.
/// </summary>
public sealed class RaceProjection
{
    private readonly object _lock = new();
    private readonly Dictionary<int, RacerTimeline> _timelines = new();
    private readonly Queue<int> _availableLanes = new();
    private readonly Dictionary<int, int> _assignedLanes = new();
    private readonly Random _random = new();

    private BearCrossingState? _activeBearCrossing;
    private int? _currentBibInGate;
    private int? _lastFinishedBib;
    private int? _countdownSeconds;
    private bool _isPaused;
    private bool _isRaceComplete;
    private TimeSpan _expectedRunTime = TimeSpan.FromSeconds(90);
    private CourseLayoutViz? _courseLayout;
    private string _discipline = "GS";

    /// <summary>
    /// Duration for finished racer fade-out effect.
    /// </summary>
    public TimeSpan FadeDuration { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Duration for DNF marker fade-out effect.
    /// </summary>
    public TimeSpan DnfFadeDuration { get; set; } = TimeSpan.FromSeconds(7);

    /// <summary>
    /// Duration for bear crossing animation.
    /// </summary>
    public TimeSpan BearCrossingDuration { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Duration for DNF tumble animation.
    /// </summary>
    public TimeSpan TumbleDuration { get; set; } = TimeSpan.FromSeconds(0.7);

    /// <summary>
    /// Offset added to visual run time to sync with TTS timing.
    /// Makes the visual skier take slightly longer to reach finish, allowing TTS to catch up.
    /// </summary>
    public TimeSpan VisualFinishOffset { get; set; } = TimeSpan.Zero;

    public RaceProjection()
    {
        ResetLanes();
    }

    /// <summary>
    /// Sets the expected run time for progress interpolation.
    /// </summary>
    /// <param name="runTime">Expected run time.</param>
    public void SetExpectedRunTime(TimeSpan runTime)
    {
        _expectedRunTime = runTime;
    }

    /// <summary>
    /// Sets the race discipline and generates the course layout.
    /// </summary>
    /// <param name="discipline">Race discipline (SL, GS, SG, DH).</param>
    public void SetDiscipline(string discipline)
    {
        lock (_lock)
        {
            _discipline = discipline;
            _courseLayout = CourseLayoutGenerator.Generate(discipline);
        }
    }

    /// <summary>
    /// Resets the projection to initial state for a new race.
    /// </summary>
    public void Reset()
    {
        lock (_lock)
        {
            _timelines.Clear();
            _assignedLanes.Clear();
            ResetLanes();
            _activeBearCrossing = null;
            _currentBibInGate = null;
            _lastFinishedBib = null;
            _countdownSeconds = null;
            _isPaused = false;
            _isRaceComplete = false;
            // Regenerate course layout with current discipline
            _courseLayout = CourseLayoutGenerator.Generate(_discipline);
        }
    }

    /// <summary>
    /// Handles a state change event from the simulation.
    /// </summary>
    public void OnStateChanged(SimulationStateChangedEventArgs args, TimeSpan simNow)
    {
        lock (_lock)
        {
            // Update current bib in gate
            _currentBibInGate = args.CurrentBibInGate != null
                ? ParseBib(args.CurrentBibInGate)
                : null;

            // Update last finished
            if (args.LastFinishedBib != null)
            {
                _lastFinishedBib = ParseBib(args.LastFinishedBib);
            }

            // Process all skier states
            foreach (var skierState in args.Skiers)
            {
                var bib = ParseBib(skierState.Bib.Value);
                if (bib == 0) continue; // Skip invalid bibs (0 = parse failed)

                var timeline = GetOrCreateTimeline(bib);
                UpdateTimelineFromSkierState(timeline, skierState, simNow);
            }

            // Handle bibs on course - assign lanes
            foreach (var bibStr in args.BibsOnCourse)
            {
                var bib = ParseBib(bibStr);
                if (bib != 0 && !_assignedLanes.ContainsKey(bib))
                {
                    AssignLane(bib);
                }
            }

            // Free lanes for racers no longer on course
            var onCourseSet = new HashSet<int>(args.BibsOnCourse.Select(ParseBib).Where(b => b != 0));
            var toRemove = _assignedLanes.Keys.Where(b => !onCourseSet.Contains(b)).ToList();
            foreach (var bib in toRemove)
            {
                FreeLane(bib);
            }
        }
    }

    /// <summary>
    /// Handles a countdown change event.
    /// </summary>
    public void OnCountdownChanged(int seconds)
    {
        lock (_lock)
        {
            _countdownSeconds = seconds > 0 ? seconds : null;
        }
    }

    /// <summary>
    /// Handles pause state change.
    /// </summary>
    public void OnPauseChanged(bool isPaused)
    {
        lock (_lock)
        {
            _isPaused = isPaused;
        }
    }

    /// <summary>
    /// Handles race completion.
    /// </summary>
    public void OnRaceCompleted()
    {
        lock (_lock)
        {
            _isRaceComplete = true;
        }
    }

    /// <summary>
    /// Triggers a bear crossing animation at a random position on the course.
    /// </summary>
    public void TriggerBearCrossing(TimeSpan simNow)
    {
        lock (_lock)
        {
            // Pick a random position on the course (between 20% and 80%)
            var progress = 0.2 + _random.NextDouble() * 0.6;

            _activeBearCrossing = new BearCrossingState
            {
                Progress = progress,
                StartTime = simNow,
                Duration = BearCrossingDuration
            };
        }
    }

    /// <summary>
    /// Builds a visualization frame for the current simulation time.
    /// </summary>
    public RaceVizFrame BuildFrame(TimeSpan simNow)
    {
        lock (_lock)
        {
            var racers = new List<RacerViz>(_timelines.Count);
            var bibsOnCourse = new List<int>();
            var gates = _courseLayout?.Gates;

            foreach (var (bib, timeline) in _timelines)
            {
                var viz = timeline.ToViz(simNow, FadeDuration, DnfFadeDuration, gates);
                racers.Add(viz);

                if (viz.Status == RacerVizStatus.OnCourse)
                {
                    bibsOnCourse.Add(bib);
                }
            }

            // Build bear crossing viz
            var bearCrossing = BuildBearCrossingViz(simNow);

            return new RaceVizFrame
            {
                SimTime = simNow,
                Racers = racers,
                BearCrossing = bearCrossing,
                BibInGate = _currentBibInGate,
                BibsOnCourse = bibsOnCourse,
                LastFinishedBib = _lastFinishedBib,
                CountdownSeconds = _countdownSeconds,
                IsPaused = _isPaused,
                IsRaceComplete = _isRaceComplete,
                CourseLayout = _courseLayout
            };
        }
    }

    private RacerTimeline GetOrCreateTimeline(int bib)
    {
        if (!_timelines.TryGetValue(bib, out var timeline))
        {
            timeline = new RacerTimeline(bib)
            {
                ExpectedRunTime = _expectedRunTime
            };
            _timelines[bib] = timeline;
        }
        return timeline;
    }

    private void UpdateTimelineFromSkierState(RacerTimeline timeline, SkierState state, TimeSpan simNow)
    {
        var previousStatus = timeline.Status;
        var newStatus = MapStatus(state.Status);

        // Track state transitions
        if (previousStatus != newStatus)
        {
            switch (newStatus)
            {
                case RacerVizStatus.InGate:
                    timeline.InGateSimTime = simNow;
                    break;

                case RacerVizStatus.OnCourse:
                    timeline.StartSimTime = simNow;
                    // Use per-racer run time if available, plus visual offset for TTS sync
                    if (state.PlannedRunTime.HasValue)
                    {
                        timeline.ExpectedRunTime = state.PlannedRunTime.Value + VisualFinishOffset;
                    }
                    AssignLane(timeline.Bib);
                    break;

                case RacerVizStatus.Finished:
                    timeline.FinishSimTime = simNow;
                    FreeLane(timeline.Bib);
                    break;

                case RacerVizStatus.Dnf:
                    timeline.DnfSimTime = simNow;
                    // Calculate crash progress based on how far they got
                    if (timeline.StartSimTime.HasValue)
                    {
                        var elapsed = simNow - timeline.StartSimTime.Value;
                        timeline.CrashProgress = CourseMath.CalculateProgress(elapsed, timeline.ExpectedRunTime);
                    }
                    else
                    {
                        timeline.CrashProgress = 0.3 + _random.NextDouble() * 0.5; // Random crash point
                    }
                    FreeLane(timeline.Bib);
                    break;

                case RacerVizStatus.Dns:
                    // DNS racers never appear on course
                    break;
            }
        }

        timeline.Status = newStatus;
    }

    private void AssignLane(int bib)
    {
        if (_assignedLanes.ContainsKey(bib))
            return;

        if (_availableLanes.Count > 0)
        {
            var lane = _availableLanes.Dequeue();
            _assignedLanes[bib] = lane;

            if (_timelines.TryGetValue(bib, out var timeline))
            {
                timeline.LaneIndex = lane;
            }
        }
    }

    private void FreeLane(int bib)
    {
        if (_assignedLanes.TryGetValue(bib, out var lane))
        {
            _assignedLanes.Remove(bib);
            _availableLanes.Enqueue(lane);
        }
    }

    private void ResetLanes()
    {
        _availableLanes.Clear();
        for (int i = 0; i < CourseMath.MaxLanes; i++)
        {
            _availableLanes.Enqueue(i);
        }
    }

    private BearCrossingViz? BuildBearCrossingViz(TimeSpan simNow)
    {
        if (_activeBearCrossing == null)
            return null;

        var age = simNow - _activeBearCrossing.StartTime;

        // Check if crossing is complete
        if (CourseMath.IsBearCrossingComplete(age, _activeBearCrossing.Duration))
        {
            _activeBearCrossing = null;
            return null;
        }

        var lateralPos = CourseMath.CalculateBearCrossingPosition(age, _activeBearCrossing.Duration);

        return new BearCrossingViz(
            Progress: _activeBearCrossing.Progress,
            LateralPosition: lateralPos,
            Age: age,
            Duration: _activeBearCrossing.Duration
        );
    }

    private static RacerVizStatus MapStatus(SkierStatus status)
    {
        return status switch
        {
            SkierStatus.NotStarted => RacerVizStatus.NotStarted,
            SkierStatus.InGate => RacerVizStatus.InGate,
            SkierStatus.OnCourse => RacerVizStatus.OnCourse,
            SkierStatus.Finished => RacerVizStatus.Finished,
            SkierStatus.DNF => RacerVizStatus.Dnf,
            SkierStatus.DNS => RacerVizStatus.Dns,
            _ => RacerVizStatus.NotStarted
        };
    }

    private static int ParseBib(string? bibStr)
    {
        if (string.IsNullOrWhiteSpace(bibStr))
            return 0;

        // Handle forerunner bibs (FA, FB, FC -> -1, -2, -3)
        if (bibStr.StartsWith("F", StringComparison.OrdinalIgnoreCase) && bibStr.Length == 2)
        {
            var letter = char.ToUpper(bibStr[1]);
            if (letter >= 'A' && letter <= 'Z')
            {
                return -(letter - 'A' + 1);
            }
        }

        // Parse numeric bibs
        if (int.TryParse(bibStr, out var bib))
        {
            return bib;
        }

        return 0;
    }

    private sealed class BearCrossingState
    {
        public double Progress { get; init; }
        public TimeSpan StartTime { get; init; }
        public TimeSpan Duration { get; init; }
    }
}
