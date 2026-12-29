using SoundType.Core.Models;
using SoundType.Core.Rules;

namespace SoundType.Tests;

public sealed class RuleEngineTests
{
    [Theory]
    [InlineData(" Editor ", "Editor.exe")]
    [InlineData("code.EXE", "code.exe")]
    [InlineData("\"C:\\Program Files\\Work\\Editor.exe\"", "Editor.exe")]
    [InlineData(" ", null)]
    [InlineData(".exe", null)]
    [InlineData("..", null)]
    [InlineData("C:\\Work\\", null)]
    public void ProcessNames_NormalizeForRulesAndHistory(string input, string? expected) =>
        Assert.Equal(expected, AppRule.NormalizeProcessName(input));

    [Fact]
    public void SupersededAllowlistEntryCannotSilenceOtherApps()
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule { ProcessName = "notes.exe", Mode = AppRuleMode.EnabledOnly });
        settings.AppRules.Add(new AppRule { ProcessName = "NOTES.exe", Mode = AppRuleMode.Default });
        var profile = RuntimePlaybackProfile.FromSettings(settings);
        Assert.False(profile.EnabledOnlyModeActive);
        Assert.True(profile.TryGetRule("notes.exe", out var rule));
        Assert.Equal(AppRuleMode.Default, rule!.Mode);
    }

    private readonly RuleEngine _engine = new();

    [Theory]
    [InlineData(AppRuleMode.Disabled)]
    [InlineData(AppRuleMode.UseSpecificPack)]
    public void ReturningToSoundTypeKeepsTheExternalAppOnlyForTheRuleEditor(AppRuleMode mode)
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule { ProcessName = "notepad.exe", Mode = mode, SoundPackId = "external" });
        var profile = RuntimePlaybackProfile.FromSettings(settings);
        KeyIdentity key = new("A", "A", KeyCategory.Character);
        var editor = new ForegroundApp().Observe("notepad.exe");
        var lab = editor.Observe("SoundType.exe");
        var typing = _engine.Decide(key, lab.ProcessName, profile, CreatePack());

        Assert.Equal("notepad.exe", lab.LastExternal);
        Assert.True(typing.ShouldPlay);
        Assert.Null(typing.SoundPackId);
        var back = lab.Observe("notepad.exe");
        var external = _engine.Decide(key, back.ProcessName, profile, CreatePack());
        Assert.Equal(mode != AppRuleMode.Disabled, external.ShouldPlay);
        if (mode == AppRuleMode.UseSpecificPack) Assert.Equal("external", external.SoundPackId);
    }

    [Fact]
    public void SoundTypePreviewsKeepOneRulePackWarmWithoutRoutingToIt()
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule { ProcessName = "code.exe", Mode = AppRuleMode.UseSpecificPack, SoundPackId = "one" });
        settings.AppRules.Add(new AppRule { ProcessName = "notepad.exe", Mode = AppRuleMode.UseSpecificPack, SoundPackId = "two" });
        var profile = RuntimePlaybackProfile.FromSettings(settings);
        var pinned = profile.ResolveRulePackForCache("notepad.exe", null);
        Assert.Equal("two", pinned);
        Assert.Equal("two", profile.ResolveRulePackForCache(ForegroundApp.SoundType, pinned));
        Assert.Null(_engine.Decide(new("A", "A", KeyCategory.Character), ForegroundApp.SoundType, profile, CreatePack()).SoundPackId);
        Assert.Equal("one", profile.ResolveRulePackForCache("code.exe", pinned));
        Assert.Null(profile.ResolveRulePackForCache("another.exe", pinned));

        settings.AppRules.Clear();
        Assert.Null(RuntimePlaybackProfile.FromSettings(settings).ResolveRulePackForCache(ForegroundApp.SoundType, pinned));
    }

    [Fact]
    public void SoundTypeFocusHonorsEnabledOnlyRulesAndGlobalMute()
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule { ProcessName = "code.exe", Mode = AppRuleMode.EnabledOnly });
        var lab = new ForegroundApp().Observe("code.exe").Observe("SOUNDTYPE.EXE");
        KeyIdentity key = new("Space", "Space", KeyCategory.Special);
        Assert.Equal("code.exe", lab.LastExternal);
        Assert.False(_engine.Decide(key, lab.ProcessName, settings, CreatePack()).ShouldPlay);
        settings.AppRules.Add(new AppRule { ProcessName = "SoundType.exe", Mode = AppRuleMode.EnabledOnly });
        Assert.True(_engine.Decide(key, lab.ProcessName, settings, CreatePack()).ShouldPlay);
        settings.Enabled = false;
        Assert.False(_engine.Decide(key, lab.ProcessName, settings, CreatePack()).ShouldPlay);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Unknown")]
    [InlineData(" ")]
    public void UnknownForegroundDoesNotReuseAnExternalAppRule(string? unavailable)
    {
        var state = new ForegroundApp().Observe("code.exe").Observe(unavailable);
        Assert.Null(state.ProcessName);
        Assert.Equal("code.exe", state.LastExternal);
    }

    [Fact]
    public void Decide_Skips_WhenAppIsMuted()
    {
        AppSettings settings = new() { Enabled = false };
        KeyIdentity key = new("A", "A", KeyCategory.Character);

        PlaybackDecision decision = _engine.Decide(key, "Code.exe", settings, CreatePack());

        Assert.False(decision.ShouldPlay);
        Assert.Equal("SoundType is muted.", decision.Reason);
    }

    [Fact]
    public void Decide_Skips_WhenKeyIsExcluded()
    {
        AppSettings settings = new();
        settings.ExcludedKeys.Add("A");

        PlaybackDecision decision = _engine.Decide(new("A", "A", KeyCategory.Character), null, settings, CreatePack());

        Assert.False(decision.ShouldPlay);
        Assert.Contains("excluded", decision.Reason);
    }

    [Fact]
    public void Decide_Skips_WhenCurrentAppIsDisabled()
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule { ProcessName = "Code.exe", Mode = AppRuleMode.Disabled });

        PlaybackDecision decision = _engine.Decide(new("A", "A", KeyCategory.Character), "Code.exe", settings, CreatePack());

        Assert.False(decision.ShouldPlay);
        Assert.Contains("Code.exe", decision.Reason);
    }

    [Fact]
    public void Decide_PlaysDefault_WhenNoAppRuleMatches()
    {
        PlaybackDecision decision = _engine.Decide(new("A", "A", KeyCategory.Character), "Code.exe", new AppSettings(), CreatePack());

        Assert.True(decision.ShouldPlay);
        Assert.Equal("normal", decision.SoundGroup);
        Assert.Null(decision.SoundPackId);
        Assert.Equal(1.0, decision.VolumeMultiplier);
    }

    [Fact]
    public void Decide_DefaultRule_PlaysWithoutSoundPackOverride()
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule
        {
            ProcessName = "Code.exe",
            Mode = AppRuleMode.Default,
            SoundPackId = "ignored-pack",
            VolumeOverride = 0.5
        });

        PlaybackDecision decision = _engine.Decide(new("A", "A", KeyCategory.Character), "Code.exe", settings, CreatePack());

        Assert.True(decision.ShouldPlay);
        Assert.Equal("normal", decision.SoundGroup);
        Assert.Null(decision.SoundPackId);
        Assert.Equal(0.5, decision.VolumeMultiplier);
    }

    [Fact]
    public void Decide_UseSpecificPack_ReturnsNonEmptySoundPackId()
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule
        {
            ProcessName = "Code.exe",
            Mode = AppRuleMode.UseSpecificPack,
            SoundPackId = "mechanical"
        });

        PlaybackDecision decision = _engine.Decide(new("A", "A", KeyCategory.Character), "Code.exe", settings, CreatePack());

        Assert.True(decision.ShouldPlay);
        Assert.Equal("mechanical", decision.SoundPackId);
    }

    [Fact]
    public void Decide_UseSpecificPack_IgnoresBlankSoundPackId()
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule
        {
            ProcessName = "Code.exe",
            Mode = AppRuleMode.UseSpecificPack,
            SoundPackId = " "
        });

        PlaybackDecision decision = _engine.Decide(new("A", "A", KeyCategory.Character), "Code.exe", settings, CreatePack());

        Assert.True(decision.ShouldPlay);
        Assert.Null(decision.SoundPackId);
    }

    [Theory]
    [InlineData(-0.2, 0.0)]
    [InlineData(0.8, 0.8)]
    [InlineData(2.0, 1.5)]
    public void Decide_ClampsVolumeOverride_WhenUsed(double overrideVolume, double expectedVolume)
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule
        {
            ProcessName = "Code.exe",
            Mode = AppRuleMode.Default,
            VolumeOverride = overrideVolume
        });

        PlaybackDecision decision = _engine.Decide(new("A", "A", KeyCategory.Character), "Code.exe", settings, CreatePack());

        Assert.True(decision.ShouldPlay);
        Assert.Equal(expectedVolume, decision.VolumeMultiplier);
    }

    [Fact]
    public void Decide_EnabledOnlyRule_PlaysForMatchingApp()
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule { ProcessName = "Code.exe", Mode = AppRuleMode.EnabledOnly });

        PlaybackDecision decision = _engine.Decide(new("A", "A", KeyCategory.Character), "Code.exe", settings, CreatePack());

        Assert.True(decision.ShouldPlay);
        Assert.Equal("normal", decision.SoundGroup);
    }

    [Fact]
    public void Decide_EnabledOnlyRules_SkipAppsWithoutEnabledOnlyRule()
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule { ProcessName = "Code.exe", Mode = AppRuleMode.EnabledOnly });

        PlaybackDecision decision = _engine.Decide(new("A", "A", KeyCategory.Character), "Notepad.exe", settings, CreatePack());

        Assert.False(decision.ShouldPlay);
        Assert.Contains("enabled-only", decision.Reason);
    }

    [Fact]
    public void Decide_NoEnabledOnlyRules_PreservesDefaultGlobalPlayback()
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule { ProcessName = "Code.exe", Mode = AppRuleMode.Default });

        PlaybackDecision decision = _engine.Decide(new("A", "A", KeyCategory.Character), "Notepad.exe", settings, CreatePack());

        Assert.True(decision.ShouldPlay);
        Assert.Equal("normal", decision.SoundGroup);
    }

    [Fact]
    public void Decide_UsesEnterGroup_WhenAvailable()
    {
        PlaybackDecision decision = _engine.Decide(new("Enter", "Enter", KeyCategory.Special), null, new AppSettings(), CreatePack());

        Assert.True(decision.ShouldPlay);
        Assert.Equal("enter", decision.SoundGroup);
    }

    [Fact]
    public void Decide_FallsBackToNormal_WhenSpecialGroupMissing()
    {
        SoundPackMetadata pack = CreatePack();
        pack.Groups.Remove("space");

        PlaybackDecision decision = _engine.Decide(new("Space", "Space", KeyCategory.Character), null, new AppSettings(), pack);

        Assert.True(decision.ShouldPlay);
        Assert.Equal("normal", decision.SoundGroup);
    }

    [Fact]
    public void ResolveGroup_UsesOverridesOfThePackThatPlays()
    {
        SoundPackMetadata active = CreatePack();
        active.KeyOverrides["LeftShift"] = "enter";
        SoundPackMetadata rulePack = CreatePack();
        rulePack.KeyOverrides.Remove("Enter");
        KeyIdentity shift = new("LeftShift", "Left Shift", KeyCategory.Modifier);

        Assert.Equal("enter", RuleEngine.ResolveGroup(shift, active));
        Assert.Equal("normal", RuleEngine.ResolveGroup(shift, rulePack));
    }

    [Fact]
    public void KeyGroupMappingOverridesPackWhenAvailableAndFallsBackAcrossPacks()
    {
        AppSettings settings = new();
        settings.KeySoundGroups["Space"] = "enter";
        KeyIdentity space = new("Space", "Space", KeyCategory.Special);
        RuntimePlaybackProfile profile = RuntimePlaybackProfile.FromSettings(settings);
        settings.KeySoundGroups.Clear();
        SoundPackMetadata pack = CreatePack();

        Assert.Equal("enter", _engine.Decide(space, null, profile, pack).SoundGroup);
        Assert.Equal("space", _engine.Decide(space, null, settings, pack).SoundGroup);
        pack.Groups.Remove("enter");
        Assert.Equal("space", profile.ResolveGroup(space, pack));
    }

    private static SoundPackMetadata CreatePack() =>
        new()
        {
            Id = "test",
            Name = "Test",
            Groups =
            {
                ["normal"] = ["normal/key.wav"],
                ["enter"] = ["enter/ding.wav"],
                ["space"] = ["space/space.wav"]
            },
            KeyOverrides =
            {
                ["Enter"] = "enter",
                ["Space"] = "space"
            }
        };
}
