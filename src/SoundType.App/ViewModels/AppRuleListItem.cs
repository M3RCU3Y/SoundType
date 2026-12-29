using System.ComponentModel;
using System.Windows.Media;
using SoundType.Core.Models;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
using MediaImageSource = System.Windows.Media.ImageSource;

namespace SoundType.App.ViewModels;

internal sealed class AppRuleListItem(AppRule rule, IReadOnlyDictionary<string, SoundPackMetadata> packsById, MediaImageSource? packImage) : INotifyPropertyChanged
{
    public AppRule Rule { get; } = rule;
    public MediaImageSource ProcessIconSource { get; } = AppVisual.ForProcess(rule.ProcessName);
    public string ProcessName => Rule.ProcessName;
    public MediaImageSource? PackImage { get; } = packImage;
    public static string Label(AppRuleMode mode) => mode switch
    {
        AppRuleMode.Default => "Use active pack",
        AppRuleMode.Disabled => "Mute app",
        AppRuleMode.EnabledOnly => "Only listed apps",
        AppRuleMode.UseSpecificPack => "Choose pack",
        _ => mode.ToString()
    };
    public static string Status(AppRuleMode mode) => mode switch
    {
        AppRuleMode.UseSpecificPack => "Custom pack",
        AppRuleMode.Default => "Library",
        AppRuleMode.Disabled => "Muted",
        _ => Label(mode)
    };
    public string ModeLabel => Status(Rule.Mode);
    public MediaBrush ModeBrush => new SolidColorBrush(Rule.Mode == AppRuleMode.Disabled
        ? MediaColor.FromRgb(240, 109, 119)
        : Rule.Mode == AppRuleMode.UseSpecificPack
            ? MediaColor.FromRgb(124, 240, 187)
            : MediaColor.FromRgb(185, 196, 204));

    public string PackDisplayName
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Rule.SoundPackId))
            {
                return Rule.Mode == AppRuleMode.Disabled ? "—" : Rule.Mode == AppRuleMode.UseSpecificPack ? "Unavailable" : "Active pack";
            }

            return packsById.TryGetValue(Rule.SoundPackId, out SoundPackMetadata? pack)
                ? pack.Name
                : Rule.SoundPackId;
        }
    }

    public int VolumePercent => (int)Math.Round(Math.Clamp(Rule.VolumeOverride ?? 1.0, 0.0, 1.5) * 100);
    public string VolumeText => Rule.Mode == AppRuleMode.Disabled ? "Muted" : $"{VolumePercent}%";
    public string LastSeenText { get; private set; } = "—";

    public event PropertyChangedEventHandler? PropertyChanged;
    public void SetLastSeen(string label)
    {
        if (LastSeenText == label) return;
        LastSeenText = label;
        PropertyChanged?.Invoke(this, new(nameof(LastSeenText)));
    }

    public override string ToString()
    {
        string pack = string.IsNullOrWhiteSpace(Rule.SoundPackId) ? "" : $" | Pack: {PackDisplayName}";
        string volume = Rule.VolumeOverride is double value ? $" | Volume: {Math.Round(value * 100)}%" : "";
        return $"{Rule.ProcessName} | {ModeLabel}{pack}{volume}";
    }
}
