using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;

namespace SoundType.App.Controls;

/// <summary>A 48 dB scale with a short visual release to keep quiet keystrokes legible.</summary>
public sealed class PeakMeter : FrameworkElement
{
    private const int Segments = 48;
    private static readonly Brush Inactive = Paint(48, 64, 85);
    private static readonly Brush Normal = Paint(84, 231, 184);
    private static readonly Brush Loud = Paint(255, 202, 119);
    private static readonly Brush Limit = Paint(255, 130, 146);
    private int _active;

    internal void Update(float peak)
    {
        int target = peak > 0 ? Math.Clamp(Segments + (int)Math.Round(20 * Math.Log10(Math.Min(peak, 1))), 0, Segments) : 0;
        int display = Math.Max(target, _active - 4);
        if (display == _active) return;
        _active = display;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double step = ActualWidth / Segments;
        for (int i = 0; i < Segments; i++)
        {
            var paint = i >= _active ? Inactive : i >= Segments - 2 ? Limit : i >= Segments - 8 ? Loud : Normal;
            dc.DrawRoundedRectangle(paint, null, new(step * (i + 0.16), 0, step * 0.68, ActualHeight), 1.1, 1.1);
        }
    }

    private static Brush Paint(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
