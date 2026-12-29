namespace SoundType.Core.Rules;

/// <summary>Playback follows focus. The rule editor separately remembers the last external app.</summary>
public readonly record struct ForegroundApp(string? ProcessName, string? LastExternal)
{
    public const string SoundType = "SoundType.exe";

    public ForegroundApp Observe(string? processName)
    {
        string? current = string.IsNullOrWhiteSpace(processName) ||
            processName.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ? null : processName;
        return new(current, IsExternal(current) ? current : LastExternal);
    }

    public static bool IsExternal(string? processName) =>
        !string.IsNullOrWhiteSpace(processName) &&
        !processName.Equals("Unknown", StringComparison.OrdinalIgnoreCase) &&
        !processName.Equals(SoundType, StringComparison.OrdinalIgnoreCase);
}
