using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Button = System.Windows.Controls.Button;

namespace SoundType.App.Controls;

/// <summary>Use the same legends on practice keys and key rule buttons.</summary>
internal static class KeycapLegend
{
    public static object Create(string code, string label, bool compact = false)
    {
        Symbol? symbol = code switch
        {
            "Left" => Symbol.ArrowLeft, "Right" => Symbol.ArrowRight,
            "Up" => Symbol.ArrowUp, "Down" => Symbol.ArrowDown,
            "LeftWindows" or "RightWindows" => Symbol.Windows,
            "Tab" => Symbol.Tab, "Backspace" => Symbol.Backspace,
            "CapsLock" => Symbol.CapsLock, "Enter" => Symbol.Return,
            "LeftShift" or "RightShift" => Symbol.Shift, "Space" => Symbol.Audio,
            _ => null
        };
        if (symbol is null) return label;
        var icon = new Glyph { Kind = symbol.Value, Size = compact ? 16 : 19, VerticalAlignment = VerticalAlignment.Center };
        if (code is "Left" or "Right" or "Up" or "Down" or "LeftWindows" or "RightWindows" ||
            compact && (code is "Backspace" or "Tab" or "CapsLock" || label.Length == 0)) return icon;
        var panel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        panel.Children.Add(icon);
        var text = new TextBlock
        {
            Text = label,
            Margin = new Thickness(compact ? 5 : 8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        text.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding(nameof(Button.Foreground))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1)
        });
        panel.Children.Add(text);
        return panel;
    }
}
