using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using SoundType.Core.Models;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Grid = System.Windows.Controls.Grid;

namespace SoundType.App.Controls;

public partial class TypingLab : System.Windows.Controls.UserControl
{
    private static readonly string[] Phrases =
    [
        "The rain slows to a whisper. A warm lamp, a quiet room and a fresh page.",
        "Pack my box with five dozen liquor jugs. Then type the last line again!",
        "Moonlight spills over the city as the last train slips into the night.",
        "A quick brown fox jumps over the lazy dog. 123, back to the start.",
        "A sunlit desk, a silver pen and a steady rhythm. Let the keys sing!",
        "Keep the lamp on for me. The night train leaves at 11:45.",
        "Soft taps, a deep thock, then a quiet chime at the end of the line.",
        "My favorite shortcut is the one I never have to think about."
    ];
    private static readonly (string Key, string Label, double Width)[][] Rows =
    [
        [("Escape","Esc",1), ..Digits(), ("OemMinus","-",1), ("OemPlus","=",1), ("Back","Backspace",2)],
        [("Tab","Tab",1.5), ..Letters("QWERTYUIOP"), ("OemOpenBrackets","[",1), ("OemCloseBrackets","]",1), ("OemPipe","\\",1.5)],
        [("Capital","Caps",1.75), ..Letters("ASDFGHJKL"), ("OemSemicolon",";",1), ("OemQuotes","'",1), ("Return","Enter",2.25)],
        [("LeftShift","Shift",2.25), ..Letters("ZXCVBNM"), ("OemComma",",",1), ("OemPeriod",".",1), ("OemQuestion","/",1), ("RightShift","Shift",2.75)],
        [("LeftCtrl","Ctrl",1.5), ("LWin","Win",1.25), ("LeftAlt","Alt",1.25), ("Space","SoundType",5.75), ("RightAlt","Alt",1.25), ("Left","Left",1), ("Up","Up",1), ("Down","Down",1), ("Right","Right",1)]
    ];
    private static IEnumerable<(string, string, double)> Letters(string keys) => keys.Select(k => (k.ToString(), k.ToString(), 1d));
    private static IEnumerable<(string, string, double)> Digits() => "1234567890".Select(k => ("D" + k, k.ToString(), 1d));
    private readonly Stopwatch _timer = new();
    private readonly Dictionary<Key, Button> _caps = [];
    private int _phrase;
    private Button? _hintKey;
    private Color _accent;
    private bool Guided => Guide.IsChecked == true;
    internal event Action<int>? ChangePack;
    internal event Action<Key>? Audition;

    public TypingLab()
    {
        InitializeComponent();
        SetPack("", null, null);
        foreach (var row in Rows)
        {
            Grid grid = new();
            Board.Children.Add(grid);
            foreach (var (code, label, width) in row)
            {
                Key key = Enum.Parse<Key>(code);
                Button cap = new()
                {
                    Content = KeycapLegend.Create(SoundType.Input.KeyIdentityMapper.FromKey(key).Code, label),
                    FontSize = width > 1.3 ? 15 : 17,
                    Style = (Style)FindResource("LiveCap")
                };
                System.Windows.Automation.AutomationProperties.SetName(cap, key == Key.Space ? "Space" : label);
                if (key is Key.Return or Key.Escape)
                {
                    cap.SetResourceReference(BackgroundProperty, "LabFace");
                    cap.SetResourceReference(BorderBrushProperty, "LabEdge");
                }
                else if (width > 1 || key is Key.Left or Key.Right or Key.Up or Key.Down)
                    cap.Background = Paint("#1A283F");
                cap.Click += (_, _) =>
                {
                    Audition?.Invoke(key);
                    FocusInput();
                };
                Grid.SetColumn(cap, grid.ColumnDefinitions.Count);
                grid.ColumnDefinitions.Add(new() { Width = new GridLength(width, GridUnitType.Star) });
                grid.Children.Add(cap);
                _caps.Add(key, cap);
            }
        }
        RenderPhrase();
    }

    internal void SetPack(string name, ImageSource? image, string? color)
    {
        Pack.Text = name;
        PackCover.ImageSource = image;
        CoverFrame.Visibility = image is null ? Visibility.Collapsed : Visibility.Visible;
        var accent = PackArtwork.ReadColor(color);
        if (accent.A == 0) accent = Color.FromRgb(121, 243, 196);
        if (_accent == accent) return;
        _accent = accent;
        Resources["KeycapAccent"] = new SolidColorBrush(accent);
        Resources["LabFace"] = Blend(0.26);
        Resources["LabEdge"] = Blend(0.48);

        Brush Blend(double weight) => new SolidColorBrush(Color.FromRgb(
            (byte)(13 + accent.R * weight), (byte)(23 + accent.G * weight), (byte)(39 + accent.B * weight)));
    }

    private static readonly Dictionary<string, Brush> Palette = [];

    private static Brush Paint(string color)
    {
        if (!Palette.TryGetValue(color, out var paint))
        {
            paint = (Brush)new System.Windows.Media.BrushConverter().ConvertFromString(color)!;
            paint.Freeze();
            Palette.Add(color, paint);
        }
        return paint;
    }

    internal void FocusInput()
    {
        if (IsVisible) Keyboard.Focus(Input);
    }

    internal void ClearSession()
    {
        _timer.Reset();
        Input.Clear();
        RenderPhrase();
    }

    internal void NextPhrase()
    {
        _phrase = (_phrase + 1) % Phrases.Length;
        ClearSession();
        FocusInput();
    }

    private void RenderPhrase()
    {
        string target = Phrases[_phrase];
        Span<bool> matches = stackalloc bool[target.Length];
        var progress = TypingProgress.Measure(Input.Text, target, matches);
        Hint.Visibility = progress.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Count.Text = progress.Count.ToString();
        CountLabel.Text = progress.Count == 1 ? "CHARACTER" : "CHARACTERS";
        Speed.Text = progress.Count < 5 || _timer.Elapsed.TotalSeconds < 1
            ? "—" : Math.Round((progress.Count - 1) / 5.0 / _timer.Elapsed.TotalMinutes).ToString();
        AccuracyGroup.Visibility = Guided ? Visibility.Visible : Visibility.Collapsed;
        Accuracy.Text = progress.Count == 0 ? "—" : $"{Math.Round(progress.Accuracy * 100)}%";

        Prompt.Inlines.Clear();
        int cursor = Guided ? progress.Compared : 0;
        for (int start = 0; start < cursor;)
        {
            int end = start + 1;
            while (end < cursor && matches[end] == matches[start]) end++;
            var run = new Run(target[start..end]) { Foreground = Paint(matches[start] ? "#79F3C4" : "#FF97A3") };
            if (!matches[start]) run.TextDecorations = TextDecorations.Underline;
            Prompt.Inlines.Add(run);
            start = end;
        }
        if (_hintKey is not null) _hintKey.Tag = null;
        _hintKey = null;
        if (Guided && cursor < target.Length)
        {
            if (_caps.TryGetValue(NextKey(target[cursor]), out _hintKey)) _hintKey.Tag = "Guide";
            Prompt.Inlines.Add(new Run(target[cursor++].ToString())
                { Background = Paint("#37646F"), Foreground = Paint("#FFFFFF") });
        }
        Prompt.Inlines.Add(new Run(target[cursor..]));
        Caption.Text = progress.Complete && Guided ? "Phrase complete! Choose New phrase for another round."
            : "Practice text clears when you leave this page or hide SoundType.";
    }

    // Key positions on the compact ANSI keyboard shown below the practice field.
    private static Key NextKey(char character) => char.ToUpperInvariant(character) switch
    {
        >= 'A' and <= 'Z' and var letter => Key.A + (letter - 'A'),
        >= '0' and <= '9' and var digit => Key.D0 + (digit - '0'),
        ' ' => Key.Space, '.' => Key.OemPeriod, ',' => Key.OemComma, '!' => Key.D1,
        ':' or ';' => Key.OemSemicolon, _ => Key.None
    };

    private void Guide_Click(object sender, RoutedEventArgs e)
    {
        RenderPhrase();
        FocusInput();
    }

    private void InputChanged(object sender, TextChangedEventArgs e)
    {
        if (Input.Text.Length == 0) _timer.Reset();
        else if (!_timer.IsRunning) _timer.Start();
        RenderPhrase();
    }

    private void KeyPressed(object sender, System.Windows.Input.KeyEventArgs e) => KeyLight(e, true);

    private void KeyReleased(object sender, System.Windows.Input.KeyEventArgs e) => KeyLight(e, false);

    private void KeyLight(System.Windows.Input.KeyEventArgs e, bool pressed)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (_caps.TryGetValue(key, out var cap)) Selector.SetIsSelected(cap, pressed);
    }

    private void InputBlur(object sender, KeyboardFocusChangedEventArgs e)
    {
        foreach (var cap in _caps.Values) Selector.SetIsSelected(cap, false);
    }

    private void Previous_Click(object sender, RoutedEventArgs e) { ChangePack?.Invoke(-1); FocusInput(); }
    private void Next_Click(object sender, RoutedEventArgs e) { ChangePack?.Invoke(1); FocusInput(); }
}
