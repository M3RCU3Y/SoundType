using MediaImageSource = System.Windows.Media.ImageSource;

namespace SoundType.App.ViewModels;

internal sealed class RecentAppChipItem(string processName)
{
    public MediaImageSource IconSource { get; } = AppVisual.ForProcess(processName);
    public string ProcessName { get; } = processName;

    public override string ToString() => ProcessName;
}
