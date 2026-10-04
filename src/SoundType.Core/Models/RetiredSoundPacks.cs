namespace SoundType.Core.Models;

/// <summary>
/// Built-in packs removed from the catalog because they duplicated another pack's audio.
/// Portable updates only add and replace files, so old installs still have these folders;
/// the library hides them and saved settings move to the pack that shipped the same sounds.
/// </summary>
public static class RetiredSoundPacks
{
    private static readonly Dictionary<string, string> Replacements = new(StringComparer.OrdinalIgnoreCase)
    {
        ["mv-mxblack-full-travel"] = "ksp-mx-black",
        ["mv-mxblue-full-travel"] = "ksp-mx-blue",
        ["mv-mxbrown-full-travel"] = "ksp-mx-brown",
        ["oga-bmaczero-typewriter"] = "opengameart-orbittypewriter"
    };

    public static bool IsRetired(string? packId) =>
        !string.IsNullOrWhiteSpace(packId) && Replacements.ContainsKey(packId);

    public static string? Resolve(string? packId) =>
        packId is not null && Replacements.TryGetValue(packId, out string? replacement) ? replacement : packId;
}
