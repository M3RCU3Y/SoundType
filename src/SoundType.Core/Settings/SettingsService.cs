using System.Text.Json;
using SoundType.Core.Models;

namespace SoundType.Core.Settings;

public sealed class SettingsService
{
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public SettingsService(string? settingsPath = null)
    {
        SettingsPath = settingsPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SoundType",
            "settings.json");
    }

    public string SettingsPath { get; }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(SettingsPath))
        {
            return new AppSettings();
        }

        try
        {
            await using FileStream stream = File.OpenRead(SettingsPath);
            AppSettings? settings = await JsonSerializer.DeserializeAsync<AppSettings>(
                stream,
                _jsonOptions,
                cancellationToken);

            return Normalize(settings, resetLegacyDefaultPanning: true);
        }
        catch (JsonException)
        {
            // Startup saves immediately, so keep the unreadable file for recovery instead of
            // silently overwriting the user's settings with defaults.
            PreserveCorruptSettingsFile();
            return new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    private void PreserveCorruptSettingsFile()
    {
        try
        {
            string backupPath = $"{SettingsPath}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}.bak";
            File.Copy(SettingsPath, backupPath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort; defaults still load.
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string settingsDirectory = Path.GetDirectoryName(SettingsPath)!;
        Directory.CreateDirectory(settingsDirectory);
        string tempPath = Path.Combine(settingsDirectory, $"{Path.GetFileName(SettingsPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            await using (FileStream stream = new(
                             tempPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 4096,
                             FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, Normalize(settings, resetLegacyDefaultPanning: false), _jsonOptions, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(tempPath, SettingsPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static AppSettings Normalize(AppSettings? settings, bool resetLegacyDefaultPanning)
    {
        settings ??= new AppSettings();
        settings.SavedMixes = SoundMix.Normalize(settings.SavedMixes);
        settings.PreviewVolume = Math.Clamp(settings.PreviewVolume, 0.0, 1.0);
        settings.MasterVolume = Math.Clamp(settings.MasterVolume, 0.0, 1.0);
        settings.PitchVariation = Math.Clamp(settings.PitchVariation, 0.0, 0.12);
        settings.SampleVariationAmount = Math.Clamp(settings.SampleVariationAmount, 0.0, 1.0);
        if (!Enum.IsDefined(settings.SampleVariationMode))
        {
            settings.SampleVariationMode = SampleVariationMode.Natural;
        }

        settings.KeyDebounceMilliseconds = Math.Clamp(settings.KeyDebounceMilliseconds, 0, 50);
        settings.EnterDingVolume = Math.Clamp(settings.EnterDingVolume, 0.0, 1.0);
        settings.EnterDingSoundGroup = string.IsNullOrWhiteSpace(settings.EnterDingSoundGroup)
            ? "random"
            : settings.EnterDingSoundGroup;
        settings.ActiveSoundPackId = string.IsNullOrWhiteSpace(settings.ActiveSoundPackId)
            ? AppSettings.DefaultSoundPackId
            : RetiredSoundPacks.Resolve(settings.ActiveSoundPackId)!;
        settings.FavoriteSoundPackIds = new HashSet<string>(
            settings.FavoriteSoundPackIds?.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => RetiredSoundPacks.Resolve(id)!) ?? [],
            StringComparer.OrdinalIgnoreCase);
        // JSON deserialization replaces the collections and drops their case-insensitive comparers.
        Dictionary<string, string> keyGroups = new(StringComparer.OrdinalIgnoreCase);
        foreach ((string code, string group) in settings.KeySoundGroups ?? [])
        {
            if (!string.IsNullOrWhiteSpace(code) && group is "normal" or "enter" or "space" or "tab" or "backspace")
                keyGroups[code] = group;
        }
        settings.KeySoundGroups = keyGroups;
        settings.ExcludedKeys = settings.ExcludedKeys is null
            ? AppSettings.DefaultExcludedKeys()
            : new HashSet<string>(
                settings.ExcludedKeys.Where(code => !string.IsNullOrWhiteSpace(code)),
                StringComparer.OrdinalIgnoreCase);
        settings.AppRules = settings.AppRules?.Where(rule => rule is not null).ToList() ?? [];
        foreach (AppRule rule in settings.AppRules)
        {
            rule.ProcessName = rule.ProcessName?.Trim() ?? "";
            rule.SoundPackId = RetiredSoundPacks.Resolve(rule.SoundPackId);
        }
        settings.GroupVolumes ??= new SoundGroupVolumeSettings();
        settings.GroupVolumes.Clamp();
        settings.Eq ??= new EqSettings();
        settings.Eq.Normalize();
        settings.Pan ??= new PanSettings();
        if (resetLegacyDefaultPanning)
        {
            settings.Pan.NormalizeLegacyDefault();
        }
        else
        {
            settings.Pan.Normalize();
        }
        return settings;
    }
}
