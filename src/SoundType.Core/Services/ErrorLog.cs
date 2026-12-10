namespace SoundType.Core.Services;

/// <summary>
/// Best-effort local error log for unexpected failures. It records exception types, messages and
/// stack traces only; it is never given key events or typed text.
/// </summary>
public sealed class ErrorLog
{
    public const long DefaultMaxBytes = 256 * 1024;
    private readonly object _gate = new();

    public ErrorLog(string? logPath = null, long maxBytes = DefaultMaxBytes)
    {
        LogPath = logPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SoundType",
            "error.log");
        MaxBytes = Math.Max(1024, maxBytes);
    }

    public string LogPath { get; }

    public long MaxBytes { get; }

    /// <summary>Appends an entry; returns false instead of throwing if the log cannot be written.</summary>
    public bool TryWrite(string context, Exception exception)
    {
        string entry = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {context}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}";
        try
        {
            lock (_gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                FileInfo file = new(LogPath);
                if (file.Exists && file.Length + entry.Length > MaxBytes)
                {
                    // Keep one previous generation so a crash loop cannot grow the log forever.
                    File.Move(LogPath, LogPath + ".old", overwrite: true);
                }

                File.AppendAllText(LogPath, entry);
                return true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
