using SoundType.Core.Models;
using SoundType.Core.Rules;
using SoundType.Core.Services;
using SoundType.Core.Settings;

namespace SoundType.Tests;

public sealed class ResilienceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SoundTypeTests", Guid.NewGuid().ToString("N"));

    public ResilienceTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public async Task LoadAsync_CorruptFile_IsPreservedBeforeDefaultsAreUsed()
    {
        string path = Path.Combine(_root, "settings.json");
        const string corrupt = "{ \"MasterVolume\": 0.3, ";
        await File.WriteAllTextAsync(path, corrupt);

        AppSettings settings = await new SettingsService(path).LoadAsync();

        Assert.Equal(new AppSettings().MasterVolume, settings.MasterVolume);
        string backup = Assert.Single(Directory.GetFiles(_root, "settings.json.corrupt-*.bak"));
        Assert.Equal(corrupt, await File.ReadAllTextAsync(backup));
    }

    [Fact]
    public async Task LoadAsync_NullRulesAndProcessNames_DoNotCrashStartup()
    {
        string path = Path.Combine(_root, "settings.json");
        await File.WriteAllTextAsync(path, """
            {
              "AppRules": [ null, { "ProcessName": null }, { "ProcessName": "  Code.exe " } ],
              "ExcludedKeys": [ "leftshift", null, "" ]
            }
            """);

        AppSettings settings = await new SettingsService(path).LoadAsync();

        Assert.Equal(2, settings.AppRules.Count);
        Assert.Equal("", settings.AppRules[0].ProcessName);
        Assert.Equal("Code.exe", settings.AppRules[1].ProcessName);
        Assert.Single(settings.ExcludedKeys);
        // JSON replaces the set, so the case-insensitive comparer must be restored.
        Assert.Contains("LeftShift", settings.ExcludedKeys);
    }

    [Fact]
    public void Profile_BlankEnabledOnlyRule_DoesNotSilenceEveryApp()
    {
        AppSettings settings = new();
        settings.AppRules.Add(new AppRule { ProcessName = " ", Mode = AppRuleMode.EnabledOnly });
        RuntimePlaybackProfile profile = RuntimePlaybackProfile.FromSettings(settings);

        PlaybackDecision decision = new RuleEngine().Decide(
            new KeyIdentity("A", "A", KeyCategory.Character), "notepad.exe", profile, activePack: null);

        Assert.False(profile.EnabledOnlyModeActive);
        Assert.True(decision.ShouldPlay);
    }

    [Fact]
    public void ErrorLog_AppendsAndRotatesAtSizeCap()
    {
        string path = Path.Combine(_root, "logs", "error.log");
        ErrorLog log = new(path, maxBytes: 2048);
        InvalidOperationException error = new(new string('x', 900));

        Assert.True(log.TryWrite("first", error));
        Assert.True(log.TryWrite("second", error));
        Assert.True(log.TryWrite("third", error));

        Assert.True(File.Exists(path + ".old"));
        Assert.Contains("third", File.ReadAllText(path));
        Assert.True(new FileInfo(path).Length <= 2048);
    }

    [Fact]
    public void ErrorLog_UnwritableLocationReturnsFalseInsteadOfThrowing()
    {
        string blocker = Path.Combine(_root, "blocker");
        File.WriteAllText(blocker, "");
        ErrorLog log = new(Path.Combine(blocker, "error.log"));

        Assert.False(log.TryWrite("context", new InvalidOperationException()));
    }
}
