using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SoundType.Core.Services;

public sealed record PortableUpdateOutcome(bool Succeeded, bool RollbackSucceeded, string Message);

public static class PortableUpdateOutcomes
{
    public static string GetPath(string installDirectory)
    {
        string normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installDirectory)).ToUpperInvariant();
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SoundType", "Updates", key + ".json");
    }

    public static PortableUpdateOutcome? ReadAndClear(string installDirectory)
    {
        string path = GetPath(installDirectory);
        try
        {
            if (!File.Exists(path)) return null;
            PortableUpdateOutcome? result = JsonSerializer.Deserialize<PortableUpdateOutcome>(File.ReadAllText(path),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            File.Delete(path);
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }
}
