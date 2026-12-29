namespace SoundType.Core.Models;

public sealed class AppRule
{
    public static string? NormalizeProcessName(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        string name = Path.GetFileName(input.Trim().Trim('"')).Trim();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4].TrimEnd();
        if (name.Length == 0 || name is "." or ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return null;
        return $"{name}.exe";
    }

    public string ProcessName { get; set; } = "";
    public AppRuleMode Mode { get; set; } = AppRuleMode.Disabled;
    public string? SoundPackId { get; set; }
    public double? VolumeOverride { get; set; }
}
