using SoundType.Core.Services;

namespace SoundType.Tests;

public sealed class RecentAppTrackerTests
{
    [Fact]
    public void Record_NormalizesProcessNames_ToStableExeDisplay()
    {
        RecentAppTracker tracker = new();

        tracker.Record("  Code  ");
        tracker.Record("notepad.exe");

        IReadOnlyList<RecentAppEntry> apps = tracker.ListRecentApps();

        Assert.Contains(apps, app => app.ProcessName == "Code.exe");
        Assert.Contains(apps, app => app.ProcessName == "notepad.exe");
    }

    [Fact]
    public void MarkInactive_UpdatesTheLastObservationWithoutRecordingAnotherSwitch()
    {
        RecentAppTracker tracker = new();
        tracker.MarkInactive("missing");
        Assert.Empty(tracker.ListRecentApps());
        tracker.Record("Notes");
        var start = Assert.Single(tracker.ListRecentApps());
        tracker.MarkInactive("notes.exe");
        var end = Assert.Single(tracker.ListRecentApps());
        Assert.True(end.LastSeenUtc > start.LastSeenUtc);
        Assert.Equal(1, end.SeenCount);
        Assert.Single(tracker.ListSwitchEvents());
        Assert.Equal("Just now", end.LastSeenLabel(end.LastSeenUtc.AddSeconds(59)));
        Assert.Equal("7m ago", end.LastSeenLabel(end.LastSeenUtc.AddMinutes(7)));
        Assert.Equal("4h ago", end.LastSeenLabel(end.LastSeenUtc.AddHours(4)));
        Assert.Equal("2d ago", end.LastSeenLabel(end.LastSeenUtc.AddDays(2)));
    }

    [Fact]
    public void Record_UpdatesKnownApp_WithoutDuplicating()
    {
        RecentAppTracker tracker = new();

        tracker.Record("Code");
        RecentAppEntry first = Assert.Single(tracker.ListRecentApps());

        tracker.Record("code.exe");
        RecentAppEntry updated = Assert.Single(tracker.ListRecentApps());

        Assert.Equal("Code.exe", updated.ProcessName);
        Assert.Equal(2, updated.SeenCount);
        Assert.Equal(first.FirstSeenUtc, updated.FirstSeenUtc);
        Assert.True(updated.LastSeenUtc >= first.LastSeenUtc);
    }

    [Fact]
    public void Record_PrunesOldestApps_WhenLimitIsExceeded()
    {
        RecentAppTracker tracker = new(limit: 2);

        tracker.Record("First");
        tracker.Record("Second");
        tracker.Record("Third");

        IReadOnlyList<RecentAppEntry> apps = tracker.ListRecentApps();

        Assert.Equal(["Third.exe", "Second.exe"], apps.Select(app => app.ProcessName));
    }

    [Fact]
    public void ListRecentApps_ReturnsNewestFirst_WhenRecordedRapidly()
    {
        RecentAppTracker tracker = new();

        tracker.Record("First");
        tracker.Record("Second");
        tracker.Record("Third");

        IReadOnlyList<RecentAppEntry> apps = tracker.ListRecentApps();

        Assert.Equal(["Third.exe", "Second.exe", "First.exe"], apps.Select(app => app.ProcessName));
        Assert.True(apps[0].LastSeenUtc > apps[1].LastSeenUtc);
        Assert.True(apps[1].LastSeenUtc > apps[2].LastSeenUtc);
    }

    [Fact]
    public void ListSwitchEvents_ReturnsRecordedSwitches_InTimelineOrder()
    {
        RecentAppTracker tracker = new();

        tracker.Record("Code");
        tracker.Record("Discord");
        tracker.Record("Chrome");

        IReadOnlyList<RecentAppSwitchEvent> events = tracker.ListSwitchEvents();

        Assert.Equal(["Code.exe", "Discord.exe", "Chrome.exe"], events.Select(app => app.ProcessName));
        Assert.Equal([0, 1, 0], events.Select(app => app.Lane));
        Assert.True(events[0].SeenUtc < events[1].SeenUtc);
        Assert.True(events[1].SeenUtc < events[2].SeenUtc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Record_IgnoresBlankProcessNames(string? processName)
    {
        RecentAppTracker tracker = new();

        tracker.Record(processName);

        Assert.Empty(tracker.ListRecentApps());
    }
}
