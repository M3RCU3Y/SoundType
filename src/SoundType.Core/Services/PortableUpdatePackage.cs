using System.IO.Compression;
using System.Security.Cryptography;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace SoundType.Core.Services;

public static class PortableUpdatePackage
{
    public const long MaxDownloadBytes = 512L * 1024 * 1024;
    public const long MaxExpandedBytes = 2L * 1024 * 1024 * 1024;

    public static void VerifyChecksum(string zipPath, string checksumText)
    {
        string[] parts = checksumText.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 1 or > 2 || parts[0].Length != 64 || !parts[0].All(Uri.IsHexDigit) ||
            (parts.Length == 2 && parts[1].TrimStart('*') != "SoundType-win-x64-Release-portable.zip"))
            throw new InvalidDataException("The update checksum is invalid.");
        using FileStream stream = File.OpenRead(zipPath);
        if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(parts[0], StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The update download did not match its checksum.");
    }

    public static IReadOnlyList<string> Validate(string zipPath)
    {
        using ZipArchive archive = ZipFile.OpenRead(zipPath);
        HashSet<string> paths = new(StringComparer.OrdinalIgnoreCase);
        List<string> files = [];
        long expanded = 0;
        if (archive.Entries.Count > 20000) throw new InvalidDataException("The update has too many files.");
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string name = entry.FullName.Replace('\\', '/');
            bool directory = name.EndsWith('/');
            string relative = name.TrimEnd('/');
            string[] segments = relative.Split('/');
            if (string.IsNullOrEmpty(relative) || name.StartsWith('/') || segments.Any(segment =>
                segment is "" or "." or ".." || segment.EndsWith('.') || segment.EndsWith(' ') ||
                segment.IndexOfAny([':', '*', '?', '"', '<', '>', '|']) >= 0 ||
                segment.Any(char.IsControl) || IsReservedName(segment)) || !paths.Add(relative) ||
                ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                throw new InvalidDataException("The update contains an unsafe or duplicate path.");
            expanded = checked(expanded + entry.Length);
            if (expanded > MaxExpandedBytes) throw new InvalidDataException("The update is too large.");
            if (!directory) files.Add(relative);
        }
        HashSet<string> filePaths = new(files, StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths)
        {
            int slash = path.LastIndexOf('/');
            while (slash >= 0)
            {
                if (filePaths.Contains(path[..slash])) throw new InvalidDataException("The update contains conflicting file paths.");
                slash = path.LastIndexOf('/', slash - 1);
            }
        }
        bool organized = filePaths.Any(path => path.StartsWith("App/", StringComparison.OrdinalIgnoreCase));
        string[] appAssemblies = files.Where(path => path.StartsWith("App/", StringComparison.OrdinalIgnoreCase) &&
            path.EndsWith("/SoundType.dll", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (organized && appAssemblies.Length != 1) throw new InvalidDataException("The update must contain exactly one app runtime.");
        string appPrefix = organized ? appAssemblies[0][..^"SoundType.dll".Length] : "";
        string[] requiredPaths = organized
            ? ["SoundType.exe", appPrefix + "SoundType.dll", appPrefix + "SoundType.runtimeconfig.json", appPrefix + "SoundType.deps.json",
                appPrefix + "hostfxr.dll", appPrefix + "hostpolicy.dll", appPrefix + "coreclr.dll"]
            : ["SoundType.exe", "SoundType.dll", "SoundType.runtimeconfig.json"];
        foreach (string required in requiredPaths)
            if (!filePaths.Contains(required) || archive.Entries.First(e =>
                    e.FullName.Replace('\\', '/').Equals(required, StringComparison.OrdinalIgnoreCase)).Length == 0)
                throw new InvalidDataException($"The update is missing {required}.");
        if (organized && files.Any(path => !path.Contains('/') && !path.Equals("SoundType.exe", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("The organized update contains unexpected loose files at its root.");
        return files;
    }

    public static void VerifyVersion(string zipPath, Version expectedVersion)
    {
        using ZipArchive archive = ZipFile.OpenRead(zipPath);
        ZipArchiveEntry? assembly = archive.Entries.FirstOrDefault(entry => entry.FullName.Replace('\\', '/').StartsWith("App/", StringComparison.OrdinalIgnoreCase) &&
            entry.FullName.Replace('\\', '/').EndsWith("/SoundType.dll", StringComparison.OrdinalIgnoreCase)) ?? archive.GetEntry("SoundType.dll");
        if (assembly is null || assembly.Length > 64 * 1024 * 1024)
            throw new InvalidDataException("The update app is missing or too large.");
        using MemoryStream bytes = new();
        using (Stream source = assembly.Open()) source.CopyTo(bytes);
        bytes.Position = 0;
        using PEReader reader = new(bytes);
        if (!reader.HasMetadata) throw new InvalidDataException("The update app is invalid.");
        Version actualVersion = reader.GetMetadataReader().GetAssemblyDefinition().Version;
        Version normalizedExpected = new(expectedVersion.Major, expectedVersion.Minor,
            Math.Max(expectedVersion.Build, 0), Math.Max(expectedVersion.Revision, 0));
        if (actualVersion != normalizedExpected)
            throw new InvalidDataException("The download's app version does not match the release. Please try again after the release is corrected.");
    }

    private static bool IsReservedName(string segment)
    {
        string name = segment.Split('.')[0].ToUpperInvariant();
        return name is "CON" or "PRN" or "AUX" or "NUL" ||
            name.Length == 4 && (name.StartsWith("COM") || name.StartsWith("LPT")) && name[3] is >= '1' and <= '9';
    }
}
