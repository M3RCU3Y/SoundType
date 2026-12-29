using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;

namespace SoundType.App.Controls;

/// <summary>Shared mixer strip. The host supplies its fader and audition action.</summary>
public sealed class MixerChannel : HeaderedContentControl
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(Symbol), typeof(MixerChannel), new PropertyMetadata(Symbol.Audio));
    public static readonly DependencyProperty PreviewButtonProperty = DependencyProperty.Register(
        nameof(PreviewButton), typeof(Button), typeof(MixerChannel));

    public Symbol Icon
    {
        get => (Symbol)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public Button PreviewButton
    {
        get => (Button)GetValue(PreviewButtonProperty);
        set => SetValue(PreviewButtonProperty, value);
    }
}
