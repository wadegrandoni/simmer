using System;
using System.Windows.Threading;

namespace Simmer.UI.Wpf.Visualization;

/// <summary>
/// Manages the render loop for race visualization, ticking at 60fps.
/// Calls the provided tick action on each frame to update the visualization.
/// </summary>
public sealed class RaceRenderLoop : IDisposable
{
    private readonly DispatcherTimer _timer;
    private readonly Action _tick;
    private bool _isRunning;
    private bool _disposed;

    /// <summary>
    /// Gets whether the render loop is currently running.
    /// </summary>
    public bool IsRunning => _isRunning;

    /// <summary>
    /// Creates a new render loop with the specified tick action and frame rate.
    /// </summary>
    /// <param name="tick">Action to call on each frame.</param>
    /// <param name="fps">Target frames per second (default 60).</param>
    public RaceRenderLoop(Action tick, int fps = 60)
    {
        _tick = tick ?? throw new ArgumentNullException(nameof(tick));

        // Clamp FPS to reasonable range
        fps = Math.Clamp(fps, 1, 120);

        _timer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(1000.0 / fps)
        };
        _timer.Tick += OnTick;
    }

    /// <summary>
    /// Starts the render loop.
    /// </summary>
    public void Start()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(RaceRenderLoop));

        if (_isRunning)
            return;

        _isRunning = true;
        _timer.Start();
    }

    /// <summary>
    /// Stops the render loop.
    /// </summary>
    public void Stop()
    {
        if (!_isRunning)
            return;

        _isRunning = false;
        _timer.Stop();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (!_isRunning || _disposed)
            return;

        try
        {
            _tick();
        }
        catch (Exception ex)
        {
            // Log but don't crash the render loop
            System.Diagnostics.Debug.WriteLine($"RaceRenderLoop tick error: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Stop();
        _timer.Tick -= OnTick;
    }
}
