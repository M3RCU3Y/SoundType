using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SoundType.Core.Models;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace SoundType.App.Controls;

/// <summary>One pack image supplies the small covers and a larger, individually lit Library scene.</summary>
internal static class PackArtwork
{
    private static readonly Color Ink = Color.FromRgb(9, 17, 32);

    public sealed record Covers(ImageSource? Thumbnail, ImageSource Gallery);

    public static Covers CreateCovers(SoundPackMetadata pack)
    {
        var image = Load(pack, 224);
        if (image is null || !TryPalette(pack, out var background, out var accent))
            return new(image, (ImageSource?)image ?? SectionArt.Library);

        // Both compositions reference the same decoded bitmap.
        var thumbnail = Draw(96, 96, dc =>
        {
            dc.DrawRectangle(new LinearGradientBrush(background, Ink, 74), null, new(0, 0, 96, 96));
            Light(dc, accent, 50, 35, 65, 62, 0.38);
            Light(dc, Colors.Black, 48, 75, 48, 18, 0.85);
            dc.DrawImage(image, new(0, 0, 96, 96));
        });
        var gallery = Draw(268, 136, dc =>
        {
            dc.DrawRectangle(new LinearGradientBrush(background, Ink, 83), null, new(0, 0, 268, 136));
            Light(dc, accent, 134, 51, 98, 77, 0.42);
            Light(dc, Colors.Black, 134, 116, 71, 20, 0.84);
            Light(dc, accent, 134, 119, 66, 7, 0.22);
            dc.DrawImage(image, new(64, -2, 140, 140));
        });
        return new(thumbnail, gallery);
    }

    public static ImageSource? Spotlight(SoundPackMetadata pack)
    {
        if (!TryPalette(pack, out var background, out var accent) || Load(pack, 512) is not { } image)
            return null;

        return Draw(372, 248, dc =>
        {
            Light(dc, background, 246, 114, 229, 160, 0.9);
            Light(dc, accent, 268, 96, 158, 125, 0.35);
            DrawStrands(dc, accent);
            Light(dc, Colors.Black, 243, 206, 129, 32, 0.8);
            Light(dc, accent, 255, 216, 99, 12, 0.22);
            dc.DrawImage(image, new(119, 0, 248, 248));
        });
    }

    private static bool TryPalette(SoundPackMetadata pack, out Color background, out Color accent)
    {
        background = ReadColor(pack.PreviewBackground);
        accent = ReadColor(pack.PreviewAccent);
        return background.A != 0 && accent.A != 0;
    }

    internal static Color ReadColor(string? value) =>
        value is { Length: 7 } && value[0] == '#' &&
        uint.TryParse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb)
            ? Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
            : Colors.Transparent;

    private static ImageSource Draw(double width, double height, Action<DrawingContext> paint)
    {
        DrawingGroup group = new();
        using (var dc = group.Open())
        {
            Rect viewport = new(0, 0, width, height);
            dc.PushClip(new RectangleGeometry(viewport));
            dc.DrawRectangle(Brushes.Transparent, null, viewport);
            paint(dc);
            dc.Pop();
        }
        var art = new DrawingImage(group);
        art.Freeze();
        return art;
    }

    private static void Light(DrawingContext dc, Color color, double x, double y, double rx, double ry, double opacity)
    {
        var transparent = Color.FromArgb(0, color.R, color.G, color.B);
        dc.DrawEllipse(new RadialGradientBrush(color, transparent) { Opacity = opacity }, null, new(x, y), rx, ry);
    }

    private static void DrawStrands(DrawingContext dc, Color accent)
    {
        var thread = new LinearGradientBrush(Color.FromRgb(113, 245, 214), accent, 0);
        for (int i = 0; i < 23; i++)
        {
            double k = i / 22d;
            StreamGeometry curve = new();
            using (var line = curve.Open())
            {
                line.BeginFigure(new(-1, 136), false, false);
                line.BezierTo(new(57, 190 - k * 68), new(66, 38 + k * 112), new(126, 113 + k * 21), true, false);
                line.BezierTo(new(234, 241 - k * 160), new(285, 34 + k * 197), new(375, 35 + k * 52), true, false);
            }
            dc.PushOpacity(0.09 + 0.46 * Math.Pow(k, 5));
            dc.DrawGeometry(null, new Pen(thread, i == 22 ? 1.8 : 0.9), curve);
            dc.Pop();
        }
    }

    // Decode on load and close the stream. A re-import can replace the file, and a broken
    // optional cover must never prevent a valid audio pack from appearing in the library.
    private static BitmapImage? Load(SoundPackMetadata pack, int size)
    {
        if (string.IsNullOrWhiteSpace(pack.PreviewImage) || string.IsNullOrWhiteSpace(pack.FolderPath)) return null;
        try
        {
            string folder = Path.GetFullPath(pack.FolderPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string path = Path.GetFullPath(Path.Combine(folder, pack.PreviewImage));
            if (!path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) ||
                Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg")) return null;

            using var stream = File.OpenRead(path);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.DecodePixelWidth = size;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or NotSupportedException
            or UnauthorizedAccessException or ArgumentException or FormatException)
        {
            return null;
        }
    }
}
