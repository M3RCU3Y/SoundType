using System.Windows.Media;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
using MediaImageSource = System.Windows.Media.ImageSource;

namespace SoundType.App.ViewModels;

internal sealed class RecentAppActivityItem(string processName, string lastSeenText, MediaColor dotColor)
{
    public MediaImageSource IconSource { get; } = AppVisual.ForProcess(processName);
    public string ProcessName { get; } = processName;
    public string LastSeenText { get; } = lastSeenText;
    public MediaBrush DotBrush { get; } = new SolidColorBrush(dotColor);
}
