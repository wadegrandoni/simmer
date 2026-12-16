using System.Windows;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using SkiaSharp.Views.WPF;

namespace Simmer.UI.Wpf.Diagnostics;

/// <summary>
/// WPF control that displays system diagnostics as cockpit-style gauges using SkiaSharp.
/// </summary>
public class DiagnosticsView : SKElement
{
    public static readonly DependencyProperty MetricsProperty =
        DependencyProperty.Register(
            nameof(Metrics),
            typeof(SystemMetrics),
            typeof(DiagnosticsView),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnMetricsChanged));

    public SystemMetrics? Metrics
    {
        get => (SystemMetrics?)GetValue(MetricsProperty);
        set => SetValue(MetricsProperty, value);
    }

    private static void OnMetricsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DiagnosticsView view)
        {
            view.InvalidateVisual();
        }
    }

    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        base.OnPaintSurface(e);

        var canvas = e.Surface.Canvas;
        var size = new SKSize(e.Info.Width, e.Info.Height);

        canvas.Clear(SKColors.Transparent);

        var metrics = Metrics ?? SystemMetrics.Empty;
        DiagnosticsRenderer.Draw(canvas, size, metrics);
    }
}
