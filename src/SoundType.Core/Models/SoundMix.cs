namespace SoundType.Core.Models;

/// <summary>A portable sound configuration. Master volume, input rules and shortcuts stay local.</summary>
public sealed class SoundMix
{
    public const int MaxNameLength = 40;
    public string Name { get; set; } = "";
    public string PackId { get; set; } = "";
    public EqSettings Eq { get; set; } = new();
    public PanSettings Pan { get; set; } = new();
    public SoundGroupVolumeSettings Levels { get; set; } = new();
    public double PitchVariation { get; set; }
    public SampleVariationMode VariationMode { get; set; } = SampleVariationMode.Natural;
    public double VariationAmount { get; set; } = 0.6;
    public bool BellEnabled { get; set; }
    public string Bell { get; set; } = "random";
    public double BellVolume { get; set; } = 0.55;

    public static SoundMix Capture(string name, AppSettings settings) => new()
    {
        Name = name.Trim(),
        PackId = settings.ActiveSoundPackId,
        Eq = settings.Eq.Copy(),
        Pan = settings.Pan.Copy(),
        Levels = settings.GroupVolumes.Copy(),
        PitchVariation = settings.PitchVariation,
        VariationMode = settings.SampleVariationMode,
        VariationAmount = settings.SampleVariationAmount,
        BellEnabled = settings.EnterDingEnabled,
        Bell = settings.EnterDingSoundGroup,
        BellVolume = settings.EnterDingVolume
    };

    public void ApplyTo(AppSettings settings)
    {
        settings.ActiveSoundPackId = PackId;
        settings.Eq = Eq.Copy();
        settings.Pan = Pan.Copy();
        settings.GroupVolumes = Levels.Copy();
        settings.PitchVariation = PitchVariation;
        settings.SampleVariationMode = VariationMode;
        settings.SampleVariationAmount = VariationAmount;
        settings.EnterDingEnabled = BellEnabled;
        settings.EnterDingSoundGroup = Bell;
        settings.EnterDingVolume = BellVolume;
    }

    public static List<SoundMix> Normalize(IEnumerable<SoundMix>? mixes)
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        List<SoundMix> result = [];
        foreach (SoundMix mix in mixes ?? [])
        {
            if (mix is null || string.IsNullOrWhiteSpace(mix.Name) || string.IsNullOrWhiteSpace(mix.PackId)) continue;
            mix.Name = mix.Name.Trim();
            if (!names.Add(mix.Name)) continue;
            mix.PackId = RetiredSoundPacks.Resolve(mix.PackId.Trim())!;
            (mix.Eq ??= new()).Normalize();
            (mix.Pan ??= new()).Normalize();
            (mix.Levels ??= new()).Clamp();
            mix.PitchVariation = Math.Clamp(mix.PitchVariation, 0, 0.12);
            mix.VariationAmount = Math.Clamp(mix.VariationAmount, 0, 1);
            if (!Enum.IsDefined(mix.VariationMode)) mix.VariationMode = SampleVariationMode.Natural;
            mix.BellVolume = Math.Clamp(mix.BellVolume, 0, 1);
            if (string.IsNullOrWhiteSpace(mix.Bell)) mix.Bell = "random";
            result.Add(mix);
        }
        return result;
    }
}
