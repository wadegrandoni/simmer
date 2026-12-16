using System.Timers;
using Simmer.Core.Timing;
using Timer = System.Timers.Timer;

namespace Simmer.Core.Evaluation;

/// <summary>
/// Watches a NatFIS race file for changes using simple polling.
/// Polls every 30 seconds and raises events when content changes.
/// </summary>
public class RaceFileWatcher : IDisposable
{
    private readonly Timer _pollingTimer;
    private readonly string _filePath;
    private readonly object _lock = new();
    private readonly ITimingProvider? _timingProvider;
    private readonly Func<bool>? _hasPendingFinishes;
    private bool _disposed;
    private string? _lastContent;

    /// <summary>
    /// Delay in milliseconds after sending save keystroke before reading file.
    /// </summary>
    public int SaveDelayMs { get; set; } = 500;

    /// <summary>
    /// Raised when the watched file has been updated and is ready to be parsed.
    /// </summary>
    public event EventHandler<RaceFileChangedEventArgs>? FileChanged;

    /// <summary>
    /// Raised when an error occurs while trying to access the file.
    /// </summary>
    public event EventHandler<string>? Error;

    /// <summary>
    /// Creates a new file watcher for the specified NatFIS file.
    /// </summary>
    /// <param name="filePath">Full path to the NatFIS file to watch.</param>
    public RaceFileWatcher(string filePath) : this(filePath, null, null)
    {
    }

    /// <summary>
    /// Creates a new file watcher with optional save-before-read support.
    /// </summary>
    /// <param name="filePath">Full path to the NatFIS file to watch.</param>
    /// <param name="timingProvider">Provider to send save keystroke to Split Second.</param>
    /// <param name="hasPendingFinishes">Function that returns true when there are pending finishes to evaluate.</param>
    public RaceFileWatcher(string filePath, ITimingProvider? timingProvider, Func<bool>? hasPendingFinishes)
    {
        _filePath = filePath;
        _timingProvider = timingProvider;
        _hasPendingFinishes = hasPendingFinishes;

        _pollingTimer = new Timer(30000) // 30 seconds
        {
            AutoReset = true
        };
        _pollingTimer.Elapsed += OnPollingTimerElapsed;
    }

    /// <summary>
    /// Starts watching the file for changes.
    /// </summary>
    public void Start()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(RaceFileWatcher));
        _pollingTimer.Start();
    }

    /// <summary>
    /// Stops watching the file.
    /// </summary>
    public void Stop()
    {
        _pollingTimer.Stop();
    }

    /// <summary>
    /// Manually triggers a file read (useful for initial load).
    /// </summary>
    public void TriggerRead()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(RaceFileWatcher));
        ReadAndRaiseEvent();
    }

    private async void OnPollingTimerElapsed(object? sender, ElapsedEventArgs e)
    {
        // If we have a timing provider and there are pending finishes,
        // send save keystroke to Split Second before reading the file
        if (_timingProvider != null && _hasPendingFinishes != null && _hasPendingFinishes())
        {
            if (_timingProvider.SendSaveKeystroke())
            {
                await Task.Delay(SaveDelayMs);
            }
        }

        ReadAndRaiseEvent();
    }

    private void ReadAndRaiseEvent()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return;
            }

            // Get the file's last write time before reading content
            var fileLastWriteTime = File.GetLastWriteTime(_filePath);

            string content;
            using (var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                content = reader.ReadToEnd();
            }

            lock (_lock)
            {
                // Only raise event if content has changed
                if (content == _lastContent)
                {
                    return;
                }
                _lastContent = content;
            }

            FileChanged?.Invoke(this, new RaceFileChangedEventArgs
            {
                FilePath = _filePath,
                Content = content,
                Timestamp = DateTime.Now,
                FileLastWriteTime = fileLastWriteTime
            });
        }
        catch (Exception ex)
        {
            Error?.Invoke(this, $"Error reading file: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _pollingTimer.Stop();
        _pollingTimer.Dispose();

        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// Event args for when a race file has been updated.
/// </summary>
public class RaceFileChangedEventArgs : EventArgs
{
    public required string FilePath { get; init; }
    public required string Content { get; init; }
    public required DateTime Timestamp { get; init; }
    public required DateTime FileLastWriteTime { get; init; }
}
