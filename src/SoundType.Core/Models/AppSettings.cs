namespace SoundType.Core.Models;

public sealed class AppSettings
{
    public const string DefaultSoundPackId = "ksp-alpaca";

    public bool Enabled { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool StartHiddenInTray { get; set; }
    // MinimizeToTray is the original on-disk name for closing to the tray.
    public bool HideWhenMinimized { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public bool ShowStartupNotification { get; set; }
    public bool ShowPackGallery { get; set; } = true;
    public double PreviewVolume { get; set; } = 0.8;
    public double MasterVolume { get; set; } = 0.72;
    public double PitchVariation { get; set; }
    public SampleVariationMode SampleVariationMode { get; set; } = SampleVariationMode.Natural;
    public double SampleVariationAmount { get; set; } = 0.6;
    public string ActiveSoundPackId { get; set; } = DefaultSoundPackId;
    public List<SoundMix> SavedMixes { get; set; } = [];
    public HashSet<string> FavoriteSoundPackIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string GlobalToggleHotkey { get; set; } = "Ctrl+Alt+L";
    public string PreviewNormalHotkey { get; set; } = "Space";
    public string NextPackHotkey { get; set; } = "Ctrl+Alt+Right";
    public string PreviousPackHotkey { get; set; } = "Ctrl+Alt+Left";
    public bool IgnoreKeyRepeats { get; set; } = true;
    public int KeyDebounceMilliseconds { get; set; } = 20;
    public bool EnterDingEnabled { get; set; }
    public double EnterDingVolume { get; set; } = 0.55;
    public string EnterDingSoundGroup { get; set; } = "random";
    public bool PauseInFullscreenApps { get; set; } = true;
    public Dictionary<string, string> KeySoundGroups { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ExcludedKeys { get; set; } = DefaultExcludedKeys();
    public List<AppRule> AppRules { get; set; } = [];
    public SoundGroupVolumeSettings GroupVolumes { get; set; } = new();
    public EqSettings Eq { get; set; } = new();
    public PanSettings Pan { get; set; } = new();

    public static HashSet<string> DefaultExcludedKeys() =>
        new(StringComparer.OrdinalIgnoreCase)
        {
            "LeftShift",
            "RightShift",
            "LeftCtrl",
            "RightCtrl",
            "LeftAlt",
            "RightAlt",
            "LeftWindows",
            "RightWindows",
            "CapsLock",
            "Escape"
        };
}
