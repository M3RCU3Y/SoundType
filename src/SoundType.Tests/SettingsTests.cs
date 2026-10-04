using SoundType.Core.Models;
using SoundType.Core.Settings;

namespace SoundType.Tests;

public sealed class SettingsTests
{
    [Fact]
    public async Task LoadAsync_ReturnsDefaults_WhenFileIsMissing()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json");
        SettingsService service = new(path);

        AppSettings settings = await service.LoadAsync();

        Assert.True(settings.Enabled);
        Assert.Equal(0.72, settings.MasterVolume);
        Assert.Equal(0.0, settings.PitchVariation);
        Assert.Equal(SampleVariationMode.Natural, settings.SampleVariationMode);
        Assert.Equal(0.6, settings.SampleVariationAmount);
        Assert.False(settings.Pan.Enabled);
        Assert.Equal(0.0, settings.Pan.Strength);
        Assert.Contains("LeftShift", settings.ExcludedKeys);
    }

    [Fact]
    public async Task SaveAndLoadAsync_RoundTripsCoreSettings()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string path = Path.Combine(root, "settings.json");
        SettingsService service = new(path);
        AppSettings original = new()
        {
            Enabled = false,
            MasterVolume = 0.25,
            PitchVariation = 0.08,
            SampleVariationMode = SampleVariationMode.Legacy,
            SampleVariationAmount = 0.9,
            StartWithWindows = true,
            StartHiddenInTray = true,
            Pan = new PanSettings { Enabled = true, Mode = PanMode.Random, Strength = 0.6 },
            ActiveSoundPackId = "soft-laptop",
            KeyDebounceMilliseconds = 24
        };
        original.FavoriteSoundPackIds.Add("ksp-alpaca");
        original.FavoriteSoundPackIds.Add("soft-laptop");
        original.Eq.SetPreset("Crisp", [-2, -1, 0, 0, 1, 2, 4, 5, 4, 3]);
        original.ExcludedKeys.Add("Tab");
        original.AppRules.Add(new AppRule { ProcessName = "Code.exe", Mode = AppRuleMode.Disabled });

        await service.SaveAsync(original);
        AppSettings restored = await service.LoadAsync();

        Assert.False(restored.Enabled);
        Assert.Equal(0.25, restored.MasterVolume);
        Assert.Equal(0.08, restored.PitchVariation);
        Assert.Equal(SampleVariationMode.Legacy, restored.SampleVariationMode);
        Assert.Equal(0.9, restored.SampleVariationAmount);
        Assert.True(restored.StartWithWindows);
        Assert.True(restored.StartHiddenInTray);
        Assert.True(restored.Pan.Enabled);
        Assert.Equal(PanMode.Random, restored.Pan.Mode);
        Assert.Equal(0.6, restored.Pan.Strength);
        Assert.Equal(10, restored.Eq.BandGainsDb.Count);
        Assert.Equal("Crisp", restored.Eq.PresetName);
        Assert.Equal("soft-laptop", restored.ActiveSoundPackId);
        Assert.Equal(24, restored.KeyDebounceMilliseconds);
        Assert.Contains("ksp-alpaca", restored.FavoriteSoundPackIds);
        Assert.Contains("soft-laptop", restored.FavoriteSoundPackIds);
        Assert.Contains("Tab", restored.ExcludedKeys);
        Assert.Contains(restored.AppRules, rule => rule.ProcessName == "Code.exe");
    }

    [Fact]
    public async Task LoadAsync_ReturnsDefaults_WhenJsonIsInvalid()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "settings.json");
        await File.WriteAllTextAsync(path, "{ not-json");
        SettingsService service = new(path);

        AppSettings settings = await service.LoadAsync();

        Assert.True(settings.Enabled);
        Assert.Equal(AppSettings.DefaultSoundPackId, settings.ActiveSoundPackId);
    }

    [Fact]
    public async Task LoadAsync_ClampsKeyDebounceMilliseconds()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "settings.json");
        await File.WriteAllTextAsync(path, """
            {
              "keyDebounceMilliseconds": 250
            }
            """);
        SettingsService service = new(path);

        AppSettings settings = await service.LoadAsync();

        Assert.Equal(50, settings.KeyDebounceMilliseconds);
    }

    [Fact]
    public async Task SaveAsync_CancellationLeavesExistingSettingsFileIntact()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "settings.json");
        await File.WriteAllTextAsync(path, """
            {
              "Enabled": false,
              "MasterVolume": 0.25,
              "ActiveSoundPackId": "existing-pack"
            }
            """);
        SettingsService service = new(path);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.SaveAsync(new AppSettings { Enabled = true }, cancellation.Token));

        AppSettings restored = await service.LoadAsync();
        Assert.False(restored.Enabled);
        Assert.Equal(0.25, restored.MasterVolume);
        Assert.Equal("existing-pack", restored.ActiveSoundPackId);
    }

    [Fact]
    public async Task LoadAsync_UsesDefaultPack_WhenActivePackIsBlank()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "settings.json");
        await File.WriteAllTextAsync(path, """
            {
              "activeSoundPackId": ""
            }
            """);
        SettingsService service = new(path);

        AppSettings settings = await service.LoadAsync();

        Assert.Equal(AppSettings.DefaultSoundPackId, settings.ActiveSoundPackId);
    }

    [Fact]
    public async Task LoadAsync_ClampsPitchVariation()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "settings.json");
        await File.WriteAllTextAsync(path, """
            {
              "pitchVariation": 0.4
            }
            """);
        SettingsService service = new(path);

        AppSettings settings = await service.LoadAsync();

        Assert.Equal(0.12, settings.PitchVariation);
    }

    [Fact]
    public async Task LoadAsync_ClampsSampleVariationAmount()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "settings.json");
        await File.WriteAllTextAsync(path, """
            {
              "sampleVariationAmount": 5.0
            }
            """);
        SettingsService service = new(path);

        AppSettings settings = await service.LoadAsync();

        Assert.Equal(1.0, settings.SampleVariationAmount);
    }

    [Fact]
    public async Task LoadAsync_PreservesExistingNumericSampleVariationModes()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "settings.json");
        await File.WriteAllTextAsync(path, """
            {
              "sampleVariationMode": 1
            }
            """);
        SettingsService service = new(path);

        AppSettings settings = await service.LoadAsync();

        Assert.Equal(SampleVariationMode.Natural, settings.SampleVariationMode);
    }

    [Fact]
    public async Task LoadAsync_ResetsInvalidSampleVariationMode()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "settings.json");
        await File.WriteAllTextAsync(path, """
            {
              "sampleVariationMode": 99
            }
            """);
        SettingsService service = new(path);

        AppSettings settings = await service.LoadAsync();

        Assert.Equal(SampleVariationMode.Natural, settings.SampleVariationMode);
    }

    [Fact]
    public async Task LoadAsync_ResetsLegacyDefaultPanning()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "settings.json");
        await File.WriteAllTextAsync(path, """
            {
              "pan": {
                "enabled": true,
                "mode": 0,
                "strength": 1.1
              }
            }
            """);
        SettingsService service = new(path);

        AppSettings settings = await service.LoadAsync();

        Assert.False(settings.Pan.Enabled);
        Assert.Equal(0.0, settings.Pan.Strength);
        Assert.Equal(PanMode.KeyPosition, settings.Pan.Mode);
    }

    [Fact]
    public async Task SaveAndLoadAsync_PersistsDisabledCenteredPanning()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string path = Path.Combine(root, "settings.json");
        SettingsService service = new(path);
        AppSettings original = new()
        {
            Pan = new PanSettings { Enabled = false, Mode = PanMode.KeyPosition, Strength = 0.0 }
        };

        await service.SaveAsync(original);
        AppSettings restored = await service.LoadAsync();

        Assert.False(restored.Pan.Enabled);
        Assert.Equal(PanMode.KeyPosition, restored.Pan.Mode);
        Assert.Equal(0.0, restored.Pan.Strength);
    }

    [Fact]
    public async Task SaveAsync_PreservesDeliberatePanning()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string path = Path.Combine(root, "settings.json");
        SettingsService service = new(path);
        AppSettings original = new()
        {
            Pan = new PanSettings { Enabled = true, Mode = PanMode.KeyPosition, Strength = 1.1 }
        };

        await service.SaveAsync(original);

        string json = await File.ReadAllTextAsync(path);
        Assert.Contains("\"Enabled\": true", json);
        Assert.Contains("\"Strength\": 1.1", json);
    }

    [Fact]
    public void EqSetBandGainDb_EnablesEqWhenAnyBandIsAudible()
    {
        EqSettings settings = new();

        settings.SetBandGainDb(4, 3.5);

        Assert.True(settings.Enabled);
        Assert.Equal(3.5, settings.GetBandGainDb(4));
    }

    [Fact]
    public void EqSetBandGainDb_DisablesEqWhenAllBandsAreFlat()
    {
        EqSettings settings = new();

        settings.SetBandGainDb(4, 3.5);
        settings.SetBandGainDb(4, 0.0);

        Assert.False(settings.Enabled);
        Assert.All(settings.BandGainsDb, gain => Assert.Equal(0.0, gain));
    }

    [Fact]
    public async Task LoadAsync_MovesRetiredDuplicatePacksToTheirSurvivingCopies()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json");
        SettingsService service = new(path);
        AppSettings original = new() { ActiveSoundPackId = "mv-mxblue-full-travel" };
        original.FavoriteSoundPackIds.Add("mv-mxbrown-full-travel");
        original.AppRules.Add(new AppRule { ProcessName = "Code.exe", Mode = AppRuleMode.UseSpecificPack, SoundPackId = "oga-bmaczero-typewriter" });
        await service.SaveAsync(original);

        AppSettings settings = await service.LoadAsync();

        Assert.Equal("ksp-mx-blue", settings.ActiveSoundPackId);
        Assert.Contains("ksp-mx-brown", settings.FavoriteSoundPackIds);
        Assert.Equal("opengameart-orbittypewriter", settings.AppRules.Single().SoundPackId);
        Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
    }
}
