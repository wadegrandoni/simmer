namespace Simmer.UI.Wpf.Diagnostics;

/// <summary>
/// Immutable record holding system diagnostics metrics.
/// </summary>
public sealed record SystemMetrics(
    float CpuPercent,
    long MemoryUsedMB,
    long MemoryTotalMB,
    float MemoryPercent,
    int ThreadCount)
{
    public static SystemMetrics Empty => new(0, 0, 0, 0, 0);
}
