namespace SoundType.Core.Services;

public sealed record RecentAppEntry(
    string ProcessName,
    DateTimeOffset FirstSeenUtc,
    DateTimeOffset LastSeenUtc,
    int SeenCount)
{
    public string LastSeenLabel(DateTimeOffset now)
    {
        TimeSpan age = now - LastSeenUtc;
        if (age.TotalMinutes < 1) return "Just now";
        if (age.TotalHours < 1) return $"{(int)age.TotalMinutes}m ago";
        if (age.TotalDays < 1) return $"{(int)age.TotalHours}h ago";
        return $"{(int)age.TotalDays}d ago";
    }
}
