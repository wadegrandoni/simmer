using System.Windows;
using System.Windows.Controls;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using SkiaSharp.Views.WPF;

namespace Simmer.UI.Wpf.Visualization;

/// <summary>
/// WPF UserControl that displays the ski course visualization using SkiaSharp.
/// </summary>
public class CourseView : SKElement
{
    public static readonly DependencyProperty FrameProperty =
        DependencyProperty.Register(
            nameof(Frame),
            typeof(RaceVizFrame),
            typeof(CourseView),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnFrameChanged));

    public RaceVizFrame? Frame
    {
        get => (RaceVizFrame?)GetValue(FrameProperty);
        set => SetValue(FrameProperty, value);
    }

    private static void OnFrameChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is CourseView view)
        {
            view.InvalidateVisual();
        }
    }

    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        base.OnPaintSurface(e);

        var canvas = e.Surface.Canvas;
        var size = new SKSize(e.Info.Width, e.Info.Height);

        canvas.Clear(SKColors.White);

        var frame = Frame;
        if (frame is null)
        {
            DrawPlaceholder(canvas, size);
            return;
        }

        CourseRenderer.Draw(canvas, size, frame);
    }

    private static void DrawPlaceholder(SKCanvas canvas, SKSize size)
    {
        // Draw a simple placeholder when no frame is available
        using var bgPaint = new SKPaint { Color = new SKColor(240, 244, 248) };
        canvas.DrawRect(0, 0, size.Width, size.Height, bgPaint);

        using var textPaint = new SKPaint
        {
            Color = new SKColor(120, 120, 120),
            TextSize = 18,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Inter", SKFontStyle.Normal),
            TextAlign = SKTextAlign.Center
        };

        canvas.DrawText("Course Visualization", size.Width / 2, size.Height / 2, textPaint);
    }
}
