using SoundType.Core.Models;

namespace SoundType.Core.Rules;

public sealed class RuntimePlaybackProfile
{
    private readonly HashSet<string> _excludedKeys;
    private readonly Dictionary<string, string> _keyGroups;
    private readonly Dictionary<string, RuntimeAppRule> _rulesByProcess;
    private readonly SoundGroupVolumeSettings _groupVolumes;

    private RuntimePlaybackProfile(
        bool enabled,
        bool ignoreKeyRepeats,
        int keyDebounceMilliseconds,
        HashSet<string> excludedKeys,
        Dictionary<string, string> keyGroups,
        Dictionary<string, RuntimeAppRule> rulesByProcess,
        bool enabledOnlyModeActive,
        SoundGroupVolumeSettings groupVolumes)
    {
        Enabled = enabled;
        IgnoreKeyRepeats = ignoreKeyRepeats;
        KeyDebounceMilliseconds = keyDebounceMilliseconds;
        _excludedKeys = excludedKeys;
        _keyGroups = keyGroups;
        _rulesByProcess = rulesByProcess;
        EnabledOnlyModeActive = enabledOnlyModeActive;
        _groupVolumes = groupVolumes;
    }

    public bool Enabled { get; }
    public bool IgnoreKeyRepeats { get; }
    public int KeyDebounceMilliseconds { get; }
    public bool EnabledOnlyModeActive { get; }

    public static RuntimePlaybackProfile FromSettings(AppSettings settings)
    {
        HashSet<string> excludedKeys = new(settings.ExcludedKeys, StringComparer.OrdinalIgnoreCase);
        Dictionary<string, RuntimeAppRule> rulesByProcess = new(StringComparer.OrdinalIgnoreCase);
        foreach (AppRule rule in settings.AppRules)
        {
            // A rule without an app name can never match, so it must not switch the whole
            // profile into enabled-only mode (which would silence every app).
            if (string.IsNullOrWhiteSpace(rule.ProcessName))
            {
                continue;
            }

            rulesByProcess[rule.ProcessName] = new RuntimeAppRule(
                rule.Mode,
                string.IsNullOrWhiteSpace(rule.SoundPackId) ? null : rule.SoundPackId,
                rule.VolumeOverride);
        }

        SoundGroupVolumeSettings groupVolumes = settings.GroupVolumes.Copy();
        groupVolumes.Clamp();

        return new RuntimePlaybackProfile(
            settings.Enabled,
            settings.IgnoreKeyRepeats,
            settings.KeyDebounceMilliseconds,
            excludedKeys,
            new(settings.KeySoundGroups, StringComparer.OrdinalIgnoreCase),
            rulesByProcess,
            rulesByProcess.Values.Any(rule => rule.Mode == AppRuleMode.EnabledOnly),
            groupVolumes);
    }

    public string ResolveGroup(KeyIdentity key, SoundPackMetadata? pack) =>
        _keyGroups.TryGetValue(key.Code, out string? group) && pack?.Groups.TryGetValue(group, out var files) == true && files.Count > 0
            ? group : RuleEngine.ResolveGroup(key, pack);

    public bool IsKeyExcluded(string code) => _excludedKeys.Contains(code);

    /// <summary>
    /// Keep one rule pack warm. While previewing in SoundType, preserve that cache slot so
    /// returning to the editor needs no decode. Playback still uses the actual foreground rule.
    /// </summary>
    public string? ResolveRulePackForCache(string? processName, string? previousPackId)
    {
        if (EnabledOnlyModeActive) return null;
        if (TryGetRule(processName, out var current) &&
            current is { Mode: AppRuleMode.UseSpecificPack, SoundPackId: { } id }) return id;
        if (!string.Equals(processName, ForegroundApp.SoundType, StringComparison.OrdinalIgnoreCase)) return null;

        string? first = null;
        foreach (var rule in _rulesByProcess.Values)
        {
            if (rule is not { Mode: AppRuleMode.UseSpecificPack, SoundPackId: { } candidate }) continue;
            if (candidate.Equals(previousPackId, StringComparison.OrdinalIgnoreCase)) return candidate;
            first ??= candidate;
        }
        return first;
    }

    public bool TryGetRule(string? processName, out RuntimeAppRule? rule)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            rule = null;
            return false;
        }

        if (_rulesByProcess.TryGetValue(processName, out RuntimeAppRule? found) && found is not null)
        {
            rule = found;
            return true;
        }

        rule = null;
        return false;
    }

    public double GetVolumeForGroup(string? group) => _groupVolumes.GetVolumeForGroup(group);
}

public sealed record RuntimeAppRule(AppRuleMode Mode, string? SoundPackId, double? VolumeOverride);
