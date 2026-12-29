using System.Windows;
using System.Windows.Media;
using MediaColor = System.Windows.Media.Color;
using MediaPen = System.Windows.Media.Pen;
using WindowsPoint = System.Windows.Point;

namespace SoundType.App.Controls;

public sealed class WaveformPreviewControl : FrameworkElement
{
    public static readonly DependencyProperty PeaksProperty = DependencyProperty.Register(
        nameof(Peaks),
        typeof(IReadOnlyList<double>),
        typeof(WaveformPreviewControl),
        new FrameworkPropertyMetadata(Array.Empty<double>(), FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double> Peaks
    {
        get => (IReadOnlyList<double>)GetValue(PeaksProperty);
        set => SetValue(PeaksProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (ActualWidth <= 24 || ActualHeight <= 20 || Peaks.Count == 0) return;

        double center = ActualHeight / 2;
        double width = ActualWidth - 24;
        MediaPen grid = new(new SolidColorBrush(MediaColor.FromArgb(50, 73, 101, 128)), 1);
        for (int i = 1; i < 8; i++)
        {
            double x = 12 + width * i / 8;
            drawingContext.DrawLine(grid, new WindowsPoint(x, 6), new WindowsPoint(x, ActualHeight - 6));
        }
        drawingContext.DrawLine(grid, new WindowsPoint(12, center), new WindowsPoint(ActualWidth - 12, center));

        // Every bucket occupies its true position in the clip, including silence.
        double step = width / Peaks.Count;
        LinearGradientBrush color = new()
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new WindowsPoint(12, 0),
            EndPoint = new WindowsPoint(ActualWidth - 12, 0),
            GradientStops =
            {
                new GradientStop(MediaColor.FromRgb(111, 249, 185), 0),
                new GradientStop(MediaColor.FromRgb(57, 223, 197), 0.5),
                new GradientStop(MediaColor.FromRgb(99, 178, 249), 1)
            }
        };
        MediaPen bar = new(color, Math.Clamp(step * 0.6, 1, 4))
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        bar.Freeze();
        for (int i = 0; i < Peaks.Count; i++)
        {
            double x = 12 + (i + 0.5) * step;
            double height = Math.Max(0.8, Math.Sqrt(Math.Clamp(Peaks[i], 0, 1)) * (center - 9));
            drawingContext.DrawLine(bar, new WindowsPoint(x, center - height), new WindowsPoint(x, center + height));
        }
    }
}
