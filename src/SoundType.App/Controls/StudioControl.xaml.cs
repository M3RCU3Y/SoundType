using System.Windows;
using SoundType.Core.Models;
using Button = System.Windows.Controls.Button;

namespace SoundType.App.Controls;

public partial class StudioControl : System.Windows.Controls.UserControl
{
    internal record Card(SoundMix Mix, System.Windows.Media.ImageSource? Cover, string Description, string BellLabel);
    internal event Action<Button, SoundMix>? Listen;
    internal event Action<SoundMix>? Apply;
    internal event Action<SoundMix>? Delete;

    public StudioControl()
    {
        InitializeComponent();
        MixName.MaxLength = SoundMix.MaxNameLength;
        MixName.TextChanged += (_, _) => Hint.Visibility = MixName.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Listen_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Card card } button) Listen?.Invoke(button, card.Mix);
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Card card }) Apply?.Invoke(card.Mix);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Card card }) Delete?.Invoke(card.Mix);
    }
}
