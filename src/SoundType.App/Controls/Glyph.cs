using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Geometry = System.Windows.Media.Geometry;
using Pen = System.Windows.Media.Pen;

namespace SoundType.App.Controls;

/// <summary>Hand-drawn 24-unit symbols. Content presenters can display a Symbol directly.</summary>
public enum Symbol
{
    Play, Stop, Previous, Next, Shuffle, Speaker, Quiet, Muted, Favorite, Star, Audio,
    Search, More, Plus, Close, Minimize, Maximize, Restore, Forward, Back, Launch,
    Import, Export, Folder, Browse, Trash, Save, Check, Reset, Refresh, Copy, Info,
    Keyboard, Console, Equalizer, Headphones, Monitor, Timer, Pitch, Performance,
    GridView, ListView, Tray, MinimizeToTray, CloseToTray, Power, Hidden, Ready, Bell, Disk, Library,
    Alert, Compare, Clear, Return, Edit, Sliders, Undo, Mix, Sound, History, Report,
    Backspace, Tab, Spacebar, Shift, CapsLock, ArrowLeft, ArrowRight, ArrowUp, ArrowDown, Windows
}

public sealed class Glyph : FrameworkElement
{
    // A symbol can have a soft tint, one solid silhouette and one rounded stroke.
    // All three layers share the same brush so contrast, animation and disabled states
    // follow the containing control. Path strings are parsed just once per symbol.
    private sealed record Shape(Geometry? Stroke, Geometry? Fill, Geometry? Tint);

    private const string StarPath = "M12 2.3 L15.1 8.5 22 9.5 17 14.4 18.2 21.3 12 18.1 5.8 21.3 7 14.4 2 9.5 8.9 8.5 Z";
    private const string SpeakerPath = "M2 9 Q2 8 3 8 H6 L10.7 4.35 Q12 3.4 12 5.2 V18.8 Q12 20.6 10.7 19.65 L6 16 H3 Q2 16 2 15 Z";
    private const string ScreenPath = "M5 4 H19 Q22 4 22 7 V15 Q22 18 19 18 H5 Q2 18 2 15 V7 Q2 4 5 4 Z";
    private const string FolderPath = "M2 8 V6 Q2 4 4 4 H9 L11.5 7 H20 Q22 7 22 9 V18 Q22 20 20 20 H4 Q2 20 2 18 Z";
    private const string WindowPath = "M5 3 H19 Q21 3 21 5 V19 Q21 21 19 21 H5 Q3 21 3 19 V5 Q3 3 5 3 Z";
    private const string Circle = "M12 2 A10 10 0 1 1 11.999 2 Z";

    private static readonly IReadOnlyDictionary<Symbol, Shape> Art = new Dictionary<Symbol, Shape>
    {
        [Symbol.GridView] = Icon("M3 3 H10 V10 H3 Z M14 3 H21 V10 H14 Z M3 14 H10 V21 H3 Z M14 14 H21 V21 H14 Z",
            tint: "M3 3 H10 V10 H3 Z M14 14 H21 V21 H14 Z"),
        [Symbol.ListView] = Icon("M9 5 H21 M9 12 H21 M9 19 H21",
            "M2 3 H6 V7 H2 Z M2 10 H6 V14 H2 Z M2 17 H6 V21 H2 Z"),
        [Symbol.Play] = Icon(fill: "M5 4.8 Q5 1.8 7.7 3.2 L20.2 10.2 Q23.1 12 20.2 13.8 L7.7 20.8 Q5 22.2 5 19.2 Z"),
        [Symbol.Stop] = Icon(fill: "M7 4 H17 Q20 4 20 7 V17 Q20 20 17 20 H7 Q4 20 4 17 V7 Q4 4 7 4 Z"),
        [Symbol.Previous] = Icon("M4 5 V19", "M20 5 Q20 2.5 17.5 4 L7.8 10.5 Q5.5 12 7.8 13.5 L17.5 20 Q20 21.5 20 19 Z"),
        [Symbol.Next] = Icon("M20 5 V19", "M4 5 Q4 2.5 6.5 4 L16.2 10.5 Q18.5 12 16.2 13.5 L6.5 20 Q4 21.5 4 19 Z"),
        [Symbol.Shuffle] = Icon("M3 6 H5 Q7 6 9 9 M3 18 H5 Q8 18 12 12 T19 6 H22 M15 15 Q17 18 19 18 H22 M19 3 L22 6 19 9 M19 15 L22 18 19 21"),
        [Symbol.Speaker] = Icon("M15.7 8.6 Q18.3 12 15.7 15.4 M19 5.5 Q24 12 19 18.5", SpeakerPath),
        [Symbol.Quiet] = Icon("M16.2 8.6 Q19.1 12 16.2 15.4", SpeakerPath),
        [Symbol.Muted] = Icon("M16.5 9.5 L22 15 M22 9.5 L16.5 15", SpeakerPath),
        [Symbol.Star] = Icon(StarPath, tint: StarPath),
        [Symbol.Favorite] = Icon(StarPath, StarPath),
        [Symbol.Spacebar] = Icon("M3 11 V15 Q3 17 5 17 H19 Q21 17 21 15 V11 M7 13 H17", tint: "M3 10 H21 V17 H3 Z"),
        [Symbol.Audio] = Icon("M3 10 V14 M7.5 6 V18 M12 3 V21 M16.5 8 V16 M21 10 V14"),
        [Symbol.Search] = Icon("M18 10.5 A7.5 7.5 0 1 1 3 10.5 A7.5 7.5 0 1 1 18 10.5 M16.1 16 L21.4 21.3", tint: "M18 10.5 A7.5 7.5 0 1 1 3 10.5 A7.5 7.5 0 1 1 18 10.5"),
        [Symbol.More] = Icon(fill: "M6 12 A2 2 0 1 1 2 12 A2 2 0 1 1 6 12 M14 12 A2 2 0 1 1 10 12 A2 2 0 1 1 14 12 M22 12 A2 2 0 1 1 18 12 A2 2 0 1 1 22 12"),
        [Symbol.Plus] = Icon("M4 12 H20 M12 4 V20"),
        [Symbol.Close] = Icon("M5 5 L19 19 M5 19 L19 5"),
        [Symbol.Minimize] = Icon("M4 12 H20"),
        [Symbol.Maximize] = Icon("M4 4 H20 V20 H4 Z"),
        [Symbol.Restore] = Icon("M4 8 H16 V20 H4 Z M8 8 V4 H20 V16 H16"),
        [Symbol.Forward] = Icon("M9 5 L16 12 9 19"),
        [Symbol.Back] = Icon("M15 5 L8 12 15 19"),
        [Symbol.Launch] = Icon("M9 5 H5 Q3 5 3 7 V19 Q3 21 5 21 H17 Q19 21 19 19 V15 M13 3 H21 V11 M10 14 L20 4"),
        [Symbol.Import] = Icon("M12 3 V15 M7 10 L12 15 17 10 M3 15 V18 Q3 21 6 21 H18 Q21 21 21 18 V15", tint: "M3 16 H21 V21 H3 Z"),
        [Symbol.Export] = Icon("M12 15 V3 M7 8 L12 3 17 8 M3 15 V18 Q3 21 6 21 H18 Q21 21 21 18 V15", tint: "M3 16 H21 V21 H3 Z"),
        [Symbol.Folder] = Icon(FolderPath + " M2 10 H22", tint: FolderPath),
        [Symbol.Browse] = Icon("M9 20 H4 Q2 20 2 18 V6 Q2 4 4 4 H9 L12 7 H20 Q22 7 22 9 V11 M2 10 H16 M20 16 A4 4 0 1 1 12 16 A4 4 0 1 1 20 16 M19 19 L22 22", tint: FolderPath),
        [Symbol.Trash] = Icon("M3 6 H21 M9 6 V3 H15 V6 M5 6 L6 20 Q6 22 8 22 H16 Q18 22 18 20 L19 6 M10 10 V17 M14 10 V17", tint: "M5 6 H19 L18 21 H6 Z"),
        [Symbol.Save] = Icon("M5 3 H16 L21 8 V19 Q21 21 19 21 H5 Q3 21 3 19 V5 Q3 3 5 3 Z M8 3 V9 H15 V3 M8 21 V14 H16 V21", tint: "M3 3 H16 L21 8 V21 H16 V14 H8 V21 H3 Z"),
        [Symbol.Check] = Icon("M3.5 12 L9.4 18 21 6"),
        [Symbol.Reset] = Icon("M3 5 V11 H9 M3.5 10.5 A9 9 0 1 1 5 17 M12 7 V12 L15 14"),
        [Symbol.Refresh] = Icon("M21 4 V10 H15 M3 20 V14 H9 M4 9 A8.5 8.5 0 0 1 20.2 9 M20 15 A8.5 8.5 0 0 1 3.8 15"),
        [Symbol.Copy] = Icon("M7 10 Q7 7 10 7 H19 Q22 7 22 10 V19 Q22 22 19 22 H10 Q7 22 7 19 Z M3 16 V5 Q3 2 6 2 H16", tint:"M7 7 H22 V22 H7 Z"),
        [Symbol.Info] = Icon(Circle + " M12 11 V17 M12 7 V7.2", tint: Circle),
        [Symbol.Keyboard] = Icon("M4 5 H20 Q23 5 23 8 V16 Q23 19 20 19 H4 Q1 19 1 16 V8 Q1 5 4 5 Z M5 9 H5.2 M9.6 9 H9.8 M14.2 9 H14.4 M18.8 9 H19 M5 12 H5.2 M9.6 12 H9.8 M14.2 12 H14.4 M18.8 12 H19 M8 15.3 H16", tint:"M2 5 H22 V19 H2 Z"),
        [Symbol.Console] = Icon(WindowPath + " M7 9 L10 12 7 15 M13 15 H17", tint:WindowPath),
        [Symbol.Equalizer] = Icon("M4 3 V6 M4 12 V21 M12 3 V13 M12 19 V21 M20 3 V8 M20 14 V21", "M1 6 H7 V12 H1 Z M9 13 H15 V19 H9 Z M17 8 H23 V14 H17 Z"),
        [Symbol.Headphones] = Icon("M3 15 V11 A9 9 0 0 1 21 11 V15 M8 12 H6 Q3 12 3 15 V17 Q3 21 7 21 H9 V12 Z M16 12 H18 Q21 12 21 15 V17 Q21 21 17 21 H15 V12 Z", tint:"M3 12 H9 V21 H3 Z M15 12 H21 V21 H15 Z"),
        [Symbol.Monitor] = Icon(ScreenPath+" M8 21 H16 M12 18 V21", tint:ScreenPath),
        [Symbol.Timer] = Icon(Circle+" M12 6 V12 L16 14",tint:Circle),
        [Symbol.Pitch] = Icon("M2 12 H5 L8 4 12 20 16 7 19 12 H22"),
        [Symbol.Performance] = Icon("M4 19 A10 10 0 1 1 20 19 H4 Z M12 14 L17 9 M5 13 H6 M12 5 V6", tint:"M4 19 A10 10 0 1 1 20 19 Z"),
        [Symbol.Tray] = Icon("M2 13 L6 5 H18 L22 13 V18 Q22 20 20 20 H4 Q2 20 2 18 Z M2 13 H8 L10 16 H14 L16 13 H22", tint:"M2 13 H22 V20 H2 Z"),
        [Symbol.MinimizeToTray] = Icon("M3 15 V18 Q3 21 6 21 H18 Q21 21 21 18 V15 M7 10 L12 15 17 10 M12 3 V15",tint:"M3 16 H21 V21 H3 Z"),
        [Symbol.CloseToTray] = Icon("M9 3 H5 Q3 3 3 5 V19 Q3 21 5 21 H9 M8 12 H21 M16 7 L21 12 16 17",tint:"M3 3 H9 V21 H3 Z"),
        [Symbol.Power] = Icon("M12 2 V11 M6.5 5.8 A9 9 0 1 0 17.5 5.8", tint:Circle),
        [Symbol.Hidden] = Icon("M3 3 L21 21 M10 5.5 Q18 4.5 22 12 L19 16 M6 7 Q3 9 2 12 Q8 21 17 18 M9 10 Q7 16 14 15"),
        [Symbol.Ready] = Icon(Circle+" M7 12 L10.5 15.5 17 9", tint:Circle),
        [Symbol.Bell] = Icon("M3 17 Q6 14 6 9 A6 6 0 0 1 18 9 Q18 14 21 17 Q22 18 20 18 H4 Q2 18 3 17 Z M10 21 Q12 23 14 21 M12 2 V3", tint:"M3 17 Q6 14 6 9 A6 6 0 0 1 18 9 Q18 14 21 17 Z"),
        [Symbol.Disk] = Icon("M2 14 L5 5 H19 L22 14 V19 H2 Z M2 13 H22 M6 16 H7 M10 16 H11",tint:"M2 14 L5 5 H19 L22 14 Z"),
        [Symbol.Library] = Icon("M3 4 V20 M8 4 V20 M12 5 L17 4 21 19 16 20 Z",tint:"M12 5 L17 4 21 19 16 20 Z"),
        [Symbol.Alert] = Icon("M2 19 L11 3 Q12 1 13 3 L22 19 Q23 21 21 21 H3 Q1 21 2 19 Z M12 9 V14 M12 17 V17.2",tint:"M2 20 L12 2 22 20 Z"),
        [Symbol.Compare] = Icon("M2 7 H21 M17 3 L21 7 17 11 M22 17 H3 M7 13 L3 17 7 21"),
        [Symbol.Clear] = Icon("M21 6 H9 L2 12 9 18 H21 Z M12 10 L16 14 M16 10 L12 14",tint:"M21 6 H9 L2 12 9 18 H21 Z"),
        [Symbol.Backspace] = Icon("M10 4 H20 Q22 4 22 6 V18 Q22 20 20 20 H10 Q8.5 20 7.5 19 L1.5 12 7.5 5 Q8.5 4 10 4 Z M12 9 L18 15 M18 9 L12 15"),
        [Symbol.Tab] = Icon("M2 12 H17 M11 6 L17 12 11 18 M21 5 V19"),
        [Symbol.Shift] = Icon("M12 3 L22 13 H17 V20 H7 V13 H2 Z", tint: "M12 3 L22 13 H17 V20 H7 V13 H2 Z"),
        [Symbol.CapsLock] = Icon("M12 2 L21 12 H17 V16 H7 V12 H3 Z M7 21 H17"),
        [Symbol.ArrowLeft] = Icon("M3 12 H21 M10 5 L3 12 10 19"),
        [Symbol.ArrowRight] = Icon("M3 12 H21 M14 5 L21 12 14 19"),
        [Symbol.ArrowUp] = Icon("M12 3 V21 M5 10 L12 3 19 10"),
        [Symbol.ArrowDown] = Icon("M12 3 V21 M5 14 L12 21 19 14"),
        [Symbol.Windows] = Icon(fill: "M2 2 H11 V11 H2 Z M13 2 H22 V11 H13 Z M2 13 H11 V22 H2 Z M13 13 H22 V22 H13 Z"),
        [Symbol.Return] = Icon("M21 5 V12 Q21 15 18 15 H3 M8 10 L3 15 8 20"),
        [Symbol.Edit] = Icon("M4 15 L16 3 Q17 2 18 3 L21 6 Q22 7 21 8 L9 20 3 21 Z M13 6 L18 11", tint:"M4 15 L17 2 22 7 9 20 3 21 Z"),
        [Symbol.Sliders] = Icon("M3 7 H6 M12 7 H21 M3 17 H12 M18 17 H21 M12 7 A3 3 0 1 1 6 7 A3 3 0 1 1 12 7 M18 17 A3 3 0 1 1 12 17 A3 3 0 1 1 18 17"),
        [Symbol.Undo] = Icon("M9 4 L3 10 9 16 M3 10 H15 A6 6 0 0 1 21 16 V20"),
        [Symbol.Mix] = Icon("M6 4 H18 M4 8 H20 M2 12 H22 V21 H2 Z M9 16.5 H15", tint:"M2 12 H22 V21 H2 Z"),
        [Symbol.Sound] = Icon("M2 9 V15 M6 6 V18 M10 3 V21 M14 9 V15 M18 6 V18 M22 10 V14"),
        [Symbol.History] = Icon("M4 12 A8 8 0 1 0 12 4 H3 M7 1 L3 4 7 8 M12 9 V13 L15 15"),
        [Symbol.Report] = Icon("M5 21 V4 Q9 1 14 4 Q17 6 21 4 V15 Q17 17 14 15 Q9 12 5 15", tint:"M5 4 Q9 1 14 4 Q17 6 21 4 V15 Q17 17 14 15 Q9 12 5 15 Z")
    };

    private static Shape Icon(string? stroke = null, string? fill = null, string? tint = null)
    {
        static Geometry? Path(string? data)
        {
            if (data == null) return null;
            var geometry = Geometry.Parse(data);
            geometry.Freeze();
            return geometry;
        }
        return new(Path(stroke), Path(fill), Path(tint));
    }

    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(Symbol), typeof(Glyph), new FrameworkPropertyMetadata(Symbol.Play, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size), typeof(double), typeof(Glyph), new FrameworkPropertyMetadata(18d,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(
        typeof(Glyph), new FrameworkPropertyMetadata(System.Windows.Media.Brushes.White,
            FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

    public Symbol Kind { get => (Symbol)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    protected override System.Windows.Size MeasureOverride(System.Windows.Size availableSize) => new(Size, Size);

    protected override void OnRender(DrawingContext dc)
    {
        var shape = Art[Kind];
        double size = Math.Min(Size, Math.Min(ActualWidth, ActualHeight));
        if (size <= 0) return;
        double ratio = size / 24;
        dc.PushTransform(new MatrixTransform(ratio, 0, 0, ratio, (ActualWidth - size) / 2, (ActualHeight - size) / 2));
        if (shape.Tint is not null)
        {
            dc.PushOpacity(0.22);
            dc.DrawGeometry(Foreground, null, shape.Tint);
            dc.Pop();
        }
        if (shape.Fill is not null) dc.DrawGeometry(Foreground, null, shape.Fill);
        if (shape.Stroke is not null)
        {
            Pen pen = new(Foreground, size <= 15 ? 2.25 : 1.95)
            {
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
            };
            dc.DrawGeometry(null, pen, shape.Stroke);
        }
        dc.Pop();
    }
}
