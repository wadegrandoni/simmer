using System;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Simmer.UI.Wpf.Diagnostics;

/// <summary>
/// ViewModel that polls system metrics (CPU, RAM, threads) every 2 seconds.
/// Uses DispatcherTimer to integrate with WPF message pump.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed partial class DiagnosticsViewModel : ObservableObject, IDisposable
{
    private readonly DispatcherTimer _timer;
    private readonly PerformanceCounter _cpuCounter;
    private bool _disposed;

    [ObservableProperty]
    private SystemMetrics _metrics = SystemMetrics.Empty;

    public DiagnosticsViewModel()
    {
        _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
        // Prime the counter (first read is always 0)
        _cpuCounter.NextValue();

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        _timer.Tick += OnTimerTick;
    }

    public void Start()
    {
        // Take an initial reading
        UpdateMetrics();
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        UpdateMetrics();
    }

    private SystemMetrics? CollectMetrics()
    {
        try
        {
            var process = Process.GetCurrentProcess();

            var cpuPercent = _cpuCounter.NextValue();
            var memoryUsedBytes = process.WorkingSet64;
            var memoryUsedMB = memoryUsedBytes / (1024 * 1024);

            // Get total physical memory from system
            var gcInfo = GC.GetGCMemoryInfo();
            var totalMemoryBytes = gcInfo.TotalAvailableMemoryBytes;
            var totalMemoryMB = totalMemoryBytes / (1024 * 1024);

            var memoryPercent = totalMemoryMB > 0
                ? (float)memoryUsedMB / totalMemoryMB * 100f
                : 0f;

            var threadCount = process.Threads.Count;

            return new SystemMetrics(
                cpuPercent,
                memoryUsedMB,
                totalMemoryMB,
                memoryPercent,
                threadCount);
        }
        catch
        {
            // Silently ignore errors - metrics will just not update
            return null;
        }
    }

    private void UpdateMetrics()
    {
        var metrics = CollectMetrics();
        if (metrics != null)
        {
            Metrics = metrics;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        _cpuCounter.Dispose();
    }
}
