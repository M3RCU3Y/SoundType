using SoundType.Core.Models;
using SoundType.Core.Settings;

namespace SoundType.Tests;

public sealed class SoundMixTests
{
    [Fact]
    public void CaptureAndApplyKeepIndependentAudioSettingsAndPreserveLocalPreferences()
    {
        var original = new AppSettings
        {
            ActiveSoundPackId = "studio", MasterVolume = 0.2, PitchVariation = 0.04,
            EnterDingSoundGroup = "ding-21", EnterDingEnabled = true, EnterDingVolume = 0.31
        };
        original.Eq.SetPreset("Thock");
        original.Pan.Balance = -0.45;
        original.GroupVolumes.Enter = 0.18;
        var mix = SoundMix.Capture(" Desk ", original);
        original.Eq.SetPreset("Flat");
        original.Pan.Balance = 0;
        original.GroupVolumes.Enter = 1;
        var local = new AppSettings { MasterVolume = 0.47, Enabled = false, PreviewVolume = 0.16 };
        local.ExcludedKeys.Add("F3");
        mix.ApplyTo(local);
        Assert.Equal("Desk", mix.Name);
        Assert.Equal("studio", local.ActiveSoundPackId);
        Assert.Equal(0.47, local.MasterVolume);
        Assert.Equal(0.16, local.PreviewVolume);
        Assert.False(local.Enabled);
        Assert.Contains("F3", local.ExcludedKeys);
        Assert.Equal("ding-21", local.EnterDingSoundGroup);
        Assert.True(local.EnterDingEnabled);
        Assert.Equal(0.31, local.EnterDingVolume);
        Assert.Equal(0.04, local.PitchVariation);
        Assert.Equal(0.18, local.GroupVolumes.Enter);
        Assert.Equal(-0.45, local.Pan.Balance);
        Assert.Equal(6, local.Eq.GetBandGainDb(0));
        local.Eq.SetBandGainDb(0, 0);
        Assert.Equal(6, mix.Eq.GetBandGainDb(0));
    }

    [Fact]
    public void NormalizeRejectsBlankAndDuplicateNamesAndRepairsIncompleteMixes()
    {
        var mix = Assert.Single(SoundMix.Normalize([
            null!, new(), new() { Name = "empty pack" },
            new() { Name = " Home ", PackId = "a", VariationAmount = 9, PitchVariation = -1,
                    Pan = new() { Balance = -8 }, Eq = new() { PreampDb = 50 }, Levels = null!, Bell = null! },
            new() { Name = "HOME", PackId = "b" }
        ]));
        Assert.Equal("a", mix.PackId);
        Assert.Equal("Home", mix.Name);
        Assert.Equal(1, mix.VariationAmount);
        Assert.Equal(0, mix.PitchVariation);
        Assert.Equal(-1, mix.Pan.Balance);
        Assert.Equal(12, mix.Eq.PreampDb);
        Assert.NotNull(mix.Levels);
        Assert.Equal("random", mix.Bell);
    }

    [Fact]
    public async Task SettingsRoundTripNamedMixAndItsEffects()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            SettingsService service = new(path);
            var settings = new AppSettings { ActiveSoundPackId = "soundtype-night-press" };
            settings.Eq.SetPreset("Typewriter");
            settings.Eq.PreampDb = -4.5;
            settings.Pan = new() { Enabled = true, Balance = 0.3 };
            settings.SavedMixes.Add(SoundMix.Capture("Paper", settings));
            await service.SaveAsync(settings);
            var loaded = Assert.Single((await service.LoadAsync()).SavedMixes);
            Assert.Equal("Paper", loaded.Name);
            Assert.Equal("Typewriter", loaded.Eq.PresetName);
            Assert.Equal(-4.5, loaded.Eq.PreampDb);
            Assert.Equal(0.3, loaded.Pan.Balance);
            Assert.Equal("soundtype-night-press", loaded.PackId);
        }
        finally { File.Delete(path); }
    }
}
