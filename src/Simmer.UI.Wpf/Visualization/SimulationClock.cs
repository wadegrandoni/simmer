using System;

namespace Simmer.UI.Wpf.Visualization;

/// <summary>
/// Tracks simulation elapsed time, accounting for speed multiplier and pause states.
/// This clock is used by the visualization layer to interpolate racer positions.
/// </summary>
public sealed class SimulationClock
{
    private DateTime _raceStartWallTime;
    private double _simulationSpeed = 1.0;
    private TimeSpan _pausedDuration = TimeSpan.Zero;
    private DateTime? _pauseStartTime;
    private bool _isRunning;

    /// <summary>
    /// Whether the clock is currently paused.
    /// </summary>
    public bool IsPaused => _pauseStartTime.HasValue;

    /// <summary>
    /// Whether the clock has been started.
    /// </summary>
    public bool IsRunning => _isRunning;

    /// <summary>
    /// The simulation speed multiplier (1.0 = real-time, 2.0 = 2x speed, etc.).
    /// </summary>
    public double SimulationSpeed => _simulationSpeed;

    /// <summary>
    /// Gets the current simulation elapsed time, accounting for speed and pauses.
    /// </summary>
    public TimeSpan SimElapsed
    {
        get
        {
            if (!_isRunning)
                return TimeSpan.Zero;

            var wallElapsed = DateTime.Now - _raceStartWallTime;

            // Subtract time spent paused
            var pauseAdjustment = _pausedDuration;
            if (_pauseStartTime.HasValue)
            {
                // Currently paused - add current pause duration
                pauseAdjustment += DateTime.Now - _pauseStartTime.Value;
            }

            var effectiveWallTime = wallElapsed - pauseAdjustment;
            if (effectiveWallTime < TimeSpan.Zero)
                effectiveWallTime = TimeSpan.Zero;

            // Apply speed multiplier
            return TimeSpan.FromTicks((long)(effectiveWallTime.Ticks * _simulationSpeed));
        }
    }

    /// <summary>
    /// Starts the simulation clock.
    /// </summary>
    /// <param name="speed">The simulation speed multiplier.</param>
    public void Start(double speed)
    {
        _simulationSpeed = speed;
        _raceStartWallTime = DateTime.Now;
        _pausedDuration = TimeSpan.Zero;
        _pauseStartTime = null;
        _isRunning = true;
    }

    /// <summary>
    /// Pauses the simulation clock.
    /// </summary>
    public void Pause()
    {
        if (!_isRunning || _pauseStartTime.HasValue)
            return;

        _pauseStartTime = DateTime.Now;
    }

    /// <summary>
    /// Resumes the simulation clock from a paused state.
    /// </summary>
    public void Resume()
    {
        if (!_isRunning || !_pauseStartTime.HasValue)
            return;

        _pausedDuration += DateTime.Now - _pauseStartTime.Value;
        _pauseStartTime = null;
    }

    /// <summary>
    /// Stops the simulation clock.
    /// </summary>
    public void Stop()
    {
        _isRunning = false;
        _pauseStartTime = null;
    }

    /// <summary>
    /// Resets the clock to initial state.
    /// </summary>
    public void Reset()
    {
        _isRunning = false;
        _pauseStartTime = null;
        _pausedDuration = TimeSpan.Zero;
        _simulationSpeed = 1.0;
    }

    /// <summary>
    /// Converts a wall-clock timestamp to simulation time.
    /// Useful for converting event timestamps to simulation elapsed time.
    /// </summary>
    /// <param name="wallTime">The wall-clock timestamp.</param>
    /// <returns>The equivalent simulation time.</returns>
    public TimeSpan WallTimeToSimTime(DateTime wallTime)
    {
        if (!_isRunning || wallTime < _raceStartWallTime)
            return TimeSpan.Zero;

        var wallElapsed = wallTime - _raceStartWallTime;
        return TimeSpan.FromTicks((long)(wallElapsed.Ticks * _simulationSpeed));
    }
}
