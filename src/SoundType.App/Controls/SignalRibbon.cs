using System.Windows;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;

namespace SoundType.App.Controls;

/// <summary>Decorative signal lines driven by the output meter. No redraws when idle.</summary>
public sealed class SignalRibbon : FrameworkElement
{
    private const int Strands = 19;
    private readonly Pen[] _pens = new Pen[Strands];
    private Color _accent;
    private double _level;
    private double _phase;

    public SignalRibbon() => SetAccent(null);

    internal void SetAccent(string? color)
    {
        var accent = PackArtwork.ReadColor(color);
        if (accent.A == 0) accent = Color.FromRgb(186, 140, 255);
        if (_accent == accent) return;
        _accent = accent;
        for (int i = 0; i < Strands; i++) _pens[i] = CreatePen(i, accent);
        InvalidateVisual();
    }

    public void Update(float peak)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        double next = Math.Max(Math.Min(peak * 3, 1), _level * 0.82);
        if (next < 0.015) next = 0;
        if (_level == 0 && next == 0) return;
        _level = next;
        _phase = (_phase + next * 0.28) % Math.Tau;
        InvalidateVisual();
    }

    private static Pen CreatePen(int index, Color accent)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new(0, 0), EndPoint = new(1, 0),
            GradientStops =
            {
                new(Color.FromArgb(50, 36, 193, 185), 0),
                new(Color.FromRgb(95, 252, 183), 0.29),
                new(Color.FromRgb(78, 213, 249), 0.6),
                new(accent, 0.83),
                new(Color.FromArgb(50, accent.R, accent.G, accent.B), 1)
            },
            Opacity = 0.22 + 0.7 * Math.Pow((double)index / Strands, 2)
        };
        var pen = new Pen(brush, index == Strands - 1 ? 1.65 : 0.95);
        pen.Freeze();
        return pen;
    }

    protected override void OnRender(DrawingContext dc)
    {
        for (int i = 0; i < Strands; i++)
        {
            double offset = i / (Strands - 1.0);
            var line = new StreamGeometry();
            using (var ctx = line.Open())
            {
                for (int x = 0; x <= 100; x++)
                {
                    double t = x / 100.0;
                    double wave = Math.Sin(t * 13 + _phase + offset * 2.5) * 0.62
                                + Math.Cos(t * 17 - _phase * 2 - offset) * 0.38;
                    double y = 0.5 + (0.33 + _level * 0.16) * wave * Math.Sin(t * Math.PI);
                    System.Windows.Point p = new(t * ActualWidth, y * ActualHeight);
                    if (x == 0) ctx.BeginFigure(p, false, false);
                    else ctx.LineTo(p, true, true);
                }
            }
            line.Freeze();
            dc.DrawGeometry(null, _pens[i], line);
        }
    }
}
