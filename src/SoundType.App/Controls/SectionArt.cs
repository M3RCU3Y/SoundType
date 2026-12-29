using System.Windows;
using System.Windows.Media;
using ColorConverter = System.Windows.Media.ColorConverter;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Geometry = System.Windows.Media.Geometry;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace SoundType.App.Controls;

/// <summary>Original layered sidebar illustrations. Each drawing is built once in a 48-unit view box.</summary>
public static class SectionArt
{
    public static DrawingImage Library { get; } = Draw(a =>
    {
        // Three staggered record sleeves and a waveform foil stamp.
        a.Shape("M6 12 L32 4 Q36 3 37 7 L40 16 10 28 Z", "#A5FFD9", "#1D9078");
        a.Shape("M8 14 L37 9 Q41 8 41 12 L42 20 H8 Z", "#73FADB", "#149885");
        a.Rect(4, 15, 40, 28, 7, "#165960", "#102D43");
        a.Rect(4, 14, 40, 26, 7, "#79FFD4", "#17B29E");
        a.Line("M5 23 Q5 15 12 15 H37", "#BEFFEA", 1.4);
        a.Line("M12 27 V29 M18 24 V32 M24 20 V35 M30 23 V32 M36 26 V29", "#083F43", 3);
    });

    public static DrawingImage Studio { get; } = Draw(a =>
    {
        // Violet turntable with a mint label and a silver tonearm.
        a.Rect(3, 8, 42, 36, 8, "#8258DF", "#40247C");
        a.Rect(3, 5, 42, 35, 8, "#D4B9FF", "#8957ED");
        a.Line("M5 14 Q5 7 12 7 H36", "#F3E9FF", 1.4);

        a.Rect(6, 10, 28, 28, 14, "#784EC9", "#DBBCFF");
        a.Rect(6, 9, 28, 28, 14, "#443A72", "#100E2A");
        a.Line("M10 21 A10 10 0 0 1 18 13 M30 25 A10 10 0 0 1 22 33", "#7466A9", 1.6);
        a.Rect(14.5, 17.5, 11, 11, 5.5, "#B4FFEB", "#31D9C6");
        a.Rect(18.5, 21.5, 3, 3, 1.5, "#202143");

        a.Rect(34, 10, 8, 8, 4, "#6840B8", "#412872");
        a.Line("M38 15 V26 L32 32", "#56398D", 4.5);
        a.Line("M38 14 V25 L32 31", "#FFF6FF", 2.6);
        a.Rect(35, 10, 6, 6, 3, "#FFFFFF", "#DDCCFF");
        a.Line("M33 30 L30 33", "#FFF4F9", 4);
    });

    public static DrawingImage Effects { get; } = Draw(a =>
    {
        a.Rect(4, 6, 40, 38, 9, "#266096", "#0B3159");
        a.Rect(4, 4, 40, 37, 9, "#56B7FB", "#2369C1");
        a.Line("M6 13 Q6 6 14 6 H35", "#A6E2FF", 1.3);
        for (int i = 0; i < 3; i++)
        {
            double x = 12 + i * 12;
            int y = i == 0 ? 16 : i == 1 ? 27 : 21;
            a.Rect(x - 2, 10, 4, 25, 2, "#102F66", "#15549C");
            a.Rect(x - 1, y, 2, 35 - y, 1, "#ACFFFC", "#62EDFF");
            a.Rect(x - 5, y - 3, 10, 9, 3, "#1B549D", "#0B336C");
            a.Rect(x - 5, y - 4, 10, 8, 3, "#F7FFFF", "#92D9FF");
            a.Rect(x - 3, y - 1, 6, 1.5, 0.75, "#6399D4");
        }
    });

    public static DrawingImage Lab { get; } = Draw(a =>
    {
        a.Rect(2, 12, 44, 29, 7, "#DF8347", "#9D4730");
        a.Rect(2, 9, 44, 28, 7, "#FFCB86", "#F18848");
        a.Rect(5, 12, 38, 22, 4, "#B0562C", "#D9693A");
        for (int row = 0; row < 3; row++)
        {
            int y = 13 + row * 7;
            for (int i = 0; i < 5; i++)
            {
                int x = 6 + i * 7;
                if (row == 2 && i is 2 or 3) continue;
                bool special = row == 0 && i == 0 || row == 1 && i == 4;
                int width = row == 2 && i == 1 ? 20 : i == 4 ? 8 : 6;
                a.Rect(x, y + 1, width, 5, 1.4, "#904728");
                a.Rect(x, y, width, 5, 1.4, special ? "#FF935D" : "#FFFFEA", special ? "#F25536" : "#FFDAA2");
            }
        }
    });

    public static DrawingImage Keys { get; } = Draw(a =>
    {
        a.Shape("M8 12 Q9 6 15 6 H33 Q39 6 40 12 L45 34 Q46 43 36 43 H12 Q2 43 3 34 Z", "#7696F7", "#2B419F");
        a.Shape("M6 38 L12 27 H36 L42 38 Q40 41 35 41 H13 Q8 41 6 38 Z", "#283B84", "#425AB6");
        a.Rect(8, 5, 32, 28, 8, "#CEE3FF", "#7194FF");
        a.Line("M10 14 Q10 7 18 7 H31", "#ECF8FF", 1.5);
        a.Line("M16 19 L22 25 32 14", "#213F98", 4);
    });

    public static DrawingImage Apps { get; } = Draw(a =>
    {
        a.Rect(4, 6, 18, 18, 6, "#AB4978", "#6B2755");
        a.Rect(4, 4, 18, 17, 6, "#FFD0EA", "#FD74B4");
        a.Rect(27, 6, 17, 18, 8, "#A25668", "#78394F");
        a.Rect(27, 4, 17, 17, 8, "#FFE4BA", "#FF8F7D");
        a.Rect(4, 28, 18, 17, 6, "#694B96", "#442E75");
        a.Rect(4, 26, 18, 16, 6, "#EBC6FF", "#A074F1");
        a.Line("M28 36 H43 M35.5 28.5 V43.5", "#8B3F74", 5.5);
        a.Line("M28 34.5 H43 M35.5 27 V42", "#FFABD3", 5);
    });

    public static DrawingImage Settings { get; } = Draw(a =>
    {
        const string cog = "M20 3 H28 L30 8 L34 10 L39 8 L44 15 L40 20 V25 L44 30 L40 37 L34 35 L30 37 L28 42 H20 L18 37 L14 35 L8 37 L4 30 L8 25 V20 L4 15 L9 8 L14 10 L18 8 Z";
        a.Context.PushTransform(new TranslateTransform(0, 2.6));
        a.Shape(cog, "#758DB6", "#344364");
        a.Context.Pop();
        a.Shape(cog, "#F1FBFF", "#8099C5");
        a.Rect(11, 10, 26, 26, 13, "#627598", "#D4E6FF");
        a.Rect(14, 13, 20, 20, 10, "#192B49", "#4E6792");
        a.Rect(17, 16, 14, 14, 7, "#091B36", "#20335A");
        a.Rect(21, 20, 6, 6, 3, "#ABFFFA", "#4DD8EC");
    });

    private static DrawingImage Draw(Action<Artist> paint)
    {
        DrawingGroup group = new();
        using (var dc = group.Open())
        {
            dc.DrawRectangle(System.Windows.Media.Brushes.Transparent, null, new Rect(0, 0, 48, 48));
            paint(new Artist(dc));
        }
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private sealed class Artist(DrawingContext dc)
    {
        public DrawingContext Context => dc;

        private static Brush Paint(string start, string? end)
        {
            var top = (Color)ColorConverter.ConvertFromString(start);
            return end is null ? new SolidColorBrush(top) : new LinearGradientBrush(
                top, (Color)ColorConverter.ConvertFromString(end), new Point(0.28, 0), new Point(0.72, 1));
        }

        public void Shape(string data, string start, string end) =>
            dc.DrawGeometry(Paint(start, end), null, Geometry.Parse(data));

        public void Rect(double x, double y, double width, double height, double radius, string start, string? end = null) =>
            dc.DrawRoundedRectangle(Paint(start, end), null, new Rect(x, y, width, height), radius, radius);

        public void Line(string data, string color, double thickness)
        {
            Pen pen = new(Paint(color, null), thickness)
            {
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
            };
            dc.DrawGeometry(null, pen, Geometry.Parse(data));
        }
    }
}
