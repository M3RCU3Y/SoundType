using System.Diagnostics;
using System.Text.Json;
using System.Security.AccessControl;
using System.Security.Principal;

namespace SoundType.Tests;

public sealed class PortableInstallerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SoundType-installer-test-" + Guid.NewGuid());
    private string Install => Path.Combine(_root, "install");
    private string Work => Path.Combine(_root, "work");
    private string Stage => Path.Combine(Work, "payload");

    public PortableInstallerTests()
    {
        Directory.CreateDirectory(Install);
        Directory.CreateDirectory(Stage);
        File.WriteAllText(Path.Combine(Install, "SoundType.exe"), "old app");
        File.WriteAllText(Path.Combine(Install, "keep.txt"), "custom pack");
        File.WriteAllText(Path.Combine(Stage, "SoundType.exe"), "new app");
        File.WriteAllText(Path.Combine(Stage, "new.dll"), "new library");
        File.WriteAllText(Path.Combine(Work, "files.json"), JsonSerializer.Serialize(new[] { "SoundType.exe", "new.dll" }));
    }

    private async Task<int> Run(params string[] extraArguments)
    {
        DirectoryInfo? repo = new(AppContext.BaseDirectory);
        while (repo is not null && !File.Exists(Path.Combine(repo.FullName, "SoundType.sln"))) repo = repo.Parent;
        ProcessStartInfo start = new("powershell.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (string arg in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(repo!.FullName,"tools","Install-SoundTypeUpdate.ps1"), "-InstallDir", Install, "-ProcessId", "2147483647", "-WorkDir", Work, "-NoRestart" }) start.ArgumentList.Add(arg);
        start.ArgumentList.Add("-ResultPath");
        start.ArgumentList.Add(Path.Combine(Work, "result.json"));
        foreach (string arg in extraArguments) start.ArgumentList.Add(arg);
        using Process process = Process.Start(start)!;
        Task<string> error = process.StandardError.ReadToEndAsync();
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));
        await process.WaitForExitAsync(timeout.Token);
        await Task.WhenAll(error, output);
        return process.ExitCode;
    }

    [Fact]
    public async Task InstallsAndPreservesUnlistedCustomFiles()
    {
        Assert.True(await Run() == 0, File.ReadAllText(Path.Combine(Work, "install.log")));
        Assert.Equal("new app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
        Assert.Equal("custom pack", File.ReadAllText(Path.Combine(Install, "keep.txt")));
        Assert.Equal("old app", File.ReadAllText(Path.Combine(Work, "backup", "SoundType.exe")));
    }

    [Fact]
    public async Task RollsBackAfterCopyFailure()
    {
        using FileStream locked = new(Path.Combine(Stage, "new.dll"), FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Equal(1, await Run());
        Assert.Equal("old app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
        Assert.False(File.Exists(Path.Combine(Install, "new.dll")));
        Assert.Equal("custom pack", File.ReadAllText(Path.Combine(Install, "keep.txt")));
        Assert.True(File.Exists(Path.Combine(Work, "journal.jsonl")));
        Assert.Contains("Rollback successful: True", File.ReadAllText(Path.Combine(Work, "install.log")));
    }

    [Fact]
    public async Task RejectsCollisionBeforeChangingInstallation()
    {
        Directory.CreateDirectory(Path.Combine(Install, "new.dll"));
        Assert.Equal(1, await Run());
        Assert.Equal("old app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
        Assert.False(File.Exists(Path.Combine(Work, "result.json")));
    }

    [Fact]
    public async Task WaitsForExplicitHandoffWithoutChangingRunningInstallation()
    {
        Task<int> run = Run("-RequireHandoff");
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(15));
        while (!File.Exists(Path.Combine(Work, "ready"))) await Task.Delay(50, timeout.Token);
        Assert.False(run.IsCompleted);
        Assert.Equal("old app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
        Assert.False(Directory.Exists(Path.Combine(Work, "backup")));
        File.WriteAllText(Path.Combine(Work, "handoff"), "install");
        Assert.Equal(0, await run);
        Assert.Contains("\"Succeeded\":  true", File.ReadAllText(Path.Combine(Work, "result.json")));
    }

    [Fact]
    public async Task ReportsFailureEvenWhenBackupFailsBeforeFirstMutation()
    {
        using FileStream locked = new(Path.Combine(Install, "SoundType.exe"), FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Equal(1, await Run());
        using JsonDocument result = JsonDocument.Parse(File.ReadAllText(Path.Combine(Work, "result.json")));
        Assert.False(result.RootElement.GetProperty("Succeeded").GetBoolean());
        Assert.True(result.RootElement.GetProperty("RollbackSucceeded").GetBoolean());
    }

    [Fact]
    public async Task RejectsParentFileCollisionBeforeHandoff()
    {
        PrepareOrganizedUpdate();
        File.WriteAllText(Path.Combine(Install, "App"), "custom file");
        Assert.Equal(1, await Run("-RequireHandoff"));
        Assert.False(File.Exists(Path.Combine(Work, "ready")));
        Assert.Equal("old app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
    }

    // Directory junctions exercise the Windows reparse-point flag without
    // requiring Developer Mode or the privilege to create symbolic links.
    private async Task CreateJunction(string path, string target)
    {
        ProcessStartInfo start = new("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
        start.Environment["JunctionPath"] = path;
        start.Environment["JunctionTarget"] = target;
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-NonInteractive");
        start.ArgumentList.Add("-Command");
        start.ArgumentList.Add("New-Item -ItemType Junction -Path $env:JunctionPath -Target $env:JunctionTarget -ErrorAction Stop | Out-Null");
        using var process = Process.Start(start)!;
        await process.WaitForExitAsync();
        Assert.Equal(0, process.ExitCode);
        Assert.True(File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint));
    }

    [Theory]
    [InlineData("App", false)]
    [InlineData("App", true)]
    [InlineData("App/SoundType.dll", true)]
    public async Task RejectsLinkedDestinationsBeforeHandoff(string relative, bool dangling)
    {
        PrepareOrganizedUpdate();
        string target = Directory.CreateDirectory(Path.Combine(_root, "outside")).FullName;
        string link = Path.Combine(Install, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        await CreateJunction(link, target);
        if (dangling) Directory.Move(target, target + "-moved");
        try
        {
            Assert.Equal(1, await Run("-RequireHandoff"));
            Assert.Contains("Update path contains a link.", File.ReadAllText(Path.Combine(Work, "install.log")));
            Assert.False(File.Exists(Path.Combine(Work, "ready")));
            Assert.Equal("old app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
            Assert.Empty(Directory.GetFileSystemEntries(dangling ? target + "-moved" : target));
        }
        finally { Directory.Delete(link); }
    }

    [Fact]
    public async Task RechecksTheDestinationAfterHandoff()
    {
        PrepareOrganizedUpdate();
        Task<int> run = Run("-RequireHandoff");
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(15));
        while (!File.Exists(Path.Combine(Work, "ready"))) await Task.Delay(50, timeout.Token);
        string target = Directory.CreateDirectory(Path.Combine(_root, "outside")).FullName;
        string link = Path.Combine(Install, "App");
        await CreateJunction(link, target);
        try
        {
            File.WriteAllText(Path.Combine(Work, "handoff"), "install");
            Assert.Equal(1, await run);
            Assert.Contains("Update path contains a link.", File.ReadAllText(Path.Combine(Work, "install.log")));
            Assert.Equal("old app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
            Assert.Empty(Directory.GetFileSystemEntries(target));
        }
        finally { Directory.Delete(link); }
    }

    [Fact]
    public async Task RejectsNonWritableDestinationWhileOriginalAppIsUntouched()
    {
        PrepareOrganizedUpdate();
        DirectoryInfo app = Directory.CreateDirectory(Path.Combine(Install, "App"));
        DirectorySecurity original = app.GetAccessControl();
        DirectorySecurity restricted = app.GetAccessControl();
        restricted.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!,
            FileSystemRights.CreateFiles, AccessControlType.Deny));
        app.SetAccessControl(restricted);
        try
        {
            Assert.Equal(1, await Run("-RequireHandoff"));
            Assert.False(File.Exists(Path.Combine(Work, "ready")));
            Assert.Equal("old app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
            Assert.Equal("old assembly", File.ReadAllText(Path.Combine(Install, "SoundType.dll")));
        }
        finally { app.SetAccessControl(original); }
    }

    [Fact]
    public async Task JournalCanBeReadWhileInstallationContinues()
    {
        string path = Path.Combine(Work, "journal.jsonl");
        File.WriteAllText(path, "");
        using FileStream observer = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        Assert.True(await Run() == 0, File.ReadAllText(Path.Combine(Work, "install.log")));
        Assert.Equal("new app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
        Assert.True(observer.Length > 0);
    }

    private void PrepareOrganizedUpdate()
    {
        Directory.CreateDirectory(Path.Combine(Stage, "App"));
        Directory.CreateDirectory(Path.Combine(Stage, "Documentation"));
        File.WriteAllText(Path.Combine(Stage, "App", "SoundType.dll"), "new assembly");
        File.WriteAllText(Path.Combine(Stage, "App", "SoundType.deps.json"), "{}");
        File.WriteAllText(Path.Combine(Stage, "Documentation", "README.md"), "new instructions");
        File.WriteAllText(Path.Combine(Install, "SoundType.dll"), "old assembly");
        File.WriteAllText(Path.Combine(Install, "README.md"), "old instructions");
        File.WriteAllText(Path.Combine(Install, "old-version-runtime.dll"), "old runtime");
        File.WriteAllText(Path.Combine(Install, "SoundType.deps.json"),
            """{"targets":{"net8":{"runtime":{"native":{"old-version-runtime.dll":{}}}}}}""");
        Directory.CreateDirectory(Path.Combine(Install, "Assets", "packs", "custom"));
        File.WriteAllText(Path.Combine(Install, "Assets", "packs", "custom", "pack.json"), "custom pack");
        File.WriteAllText(Path.Combine(Install, "custom.dll"), "custom file");
        File.WriteAllText(Path.Combine(Work, "files.json"), JsonSerializer.Serialize(new[] {
            "SoundType.exe", "App/SoundType.dll", "App/SoundType.deps.json", "Documentation/README.md" }));
    }

    [Fact]
    public async Task MigratesFlatReleaseAndRemovesOnlyOwnedLegacyFiles()
    {
        PrepareOrganizedUpdate();
        Assert.True(await Run() == 0, File.ReadAllText(Path.Combine(Work, "install.log")));
        Assert.Equal("new assembly", File.ReadAllText(Path.Combine(Install, "App", "SoundType.dll")));
        Assert.Equal("new instructions", File.ReadAllText(Path.Combine(Install, "Documentation", "README.md")));
        Assert.False(File.Exists(Path.Combine(Install, "SoundType.dll")));
        Assert.False(File.Exists(Path.Combine(Install, "SoundType.deps.json")));
        Assert.False(File.Exists(Path.Combine(Install, "old-version-runtime.dll")));
        Assert.False(File.Exists(Path.Combine(Install, "README.md")));
        Assert.Equal("custom file", File.ReadAllText(Path.Combine(Install, "custom.dll")));
        Assert.Equal("custom pack", File.ReadAllText(Path.Combine(Install, "Assets", "packs", "custom", "pack.json")));
    }

    [Fact]
    public async Task RestoresRetiredFlatFilesWhenOrganizedInstallFails()
    {
        PrepareOrganizedUpdate();
        using FileStream locked = new(Path.Combine(Stage, "Documentation", "README.md"), FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Equal(1, await Run());
        Assert.Equal("old app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
        Assert.Equal("old assembly", File.ReadAllText(Path.Combine(Install, "SoundType.dll")));
        Assert.Equal("old instructions", File.ReadAllText(Path.Combine(Install, "README.md")));
        Assert.Equal("old runtime", File.ReadAllText(Path.Combine(Install, "old-version-runtime.dll")));
        Assert.False(File.Exists(Path.Combine(Install, "App", "SoundType.dll")));
        Assert.Contains("Rollback successful: True", File.ReadAllText(Path.Combine(Work, "install.log")));
    }

    [Fact]
    public async Task RestoresRemovedLegacyFilesAfterExecutableCommit()
    {
        PrepareOrganizedUpdate();
        using FileStream locked = new(Path.Combine(Install, "old-version-runtime.dll"), FileMode.Open, FileAccess.Read, FileShare.Read);
        Assert.Equal(1, await Run());
        Assert.Equal("old app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
        Assert.Equal("old assembly", File.ReadAllText(Path.Combine(Install, "SoundType.dll")));
        Assert.False(File.Exists(Path.Combine(Install, "App", "SoundType.dll")));
        Assert.Contains("Rollback successful: True", File.ReadAllText(Path.Combine(Work, "install.log")));
    }

    [Fact]
    public async Task KeepsCurrentRuntimeIntactUntilExecutableCommit()
    {
        PrepareOrganizedUpdate();
        string next = Path.Combine(Stage, "App", "Runtime-123456789abc");
        Directory.CreateDirectory(next);
        foreach (string file in Directory.GetFiles(Path.Combine(Stage, "App"))) File.Move(file, Path.Combine(next, Path.GetFileName(file)));
        string previous = Path.Combine(Install, "App", "Runtime-abcdef123456");
        Directory.CreateDirectory(previous);
        File.WriteAllText(Path.Combine(previous, "SoundType.dll"), "current assembly");
        File.WriteAllText(Path.Combine(previous, "SoundType.deps.json"), "{}");
        File.WriteAllText(Path.Combine(Work, "files.json"), JsonSerializer.Serialize(new[] {
            "App/Runtime-123456789abc/SoundType.dll", "App/Runtime-123456789abc/SoundType.deps.json", "Documentation/README.md", "SoundType.exe" }));
        using FileStream locked = new(Path.Combine(Stage, "SoundType.exe"), FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Equal(1, await Run());
        Assert.Equal("old app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
        Assert.Equal("current assembly", File.ReadAllText(Path.Combine(previous, "SoundType.dll")));
        Assert.DoesNotContain("\"Operation\":\"Delete\"", File.ReadAllText(Path.Combine(Work, "journal.jsonl")));
    }

    public void Dispose() => Directory.Delete(_root, true);
    [Fact]
    public async Task RejectsOverwriteOfAnInstalledBuildBeforeHandoff()
    {
        PrepareOrganizedUpdate();
        string prefix = "App/Runtime-123456789abc";
        Directory.CreateDirectory(Path.Combine(Install, prefix));
        File.WriteAllText(Path.Combine(Install, prefix, "SoundType.dll"), "existing app build");
        Directory.CreateDirectory(Path.Combine(Stage, prefix));
        File.Move(Path.Combine(Stage, "App", "SoundType.dll"), Path.Combine(Stage, prefix, "SoundType.dll"));
        File.WriteAllText(Path.Combine(Work, "files.json"), JsonSerializer.Serialize(new[] { "SoundType.exe", prefix + "/SoundType.dll" }));
        Assert.Equal(1, await Run("-RequireHandoff"));
        Assert.False(File.Exists(Path.Combine(Work, "ready")));
        Assert.Equal("old app", File.ReadAllText(Path.Combine(Install, "SoundType.exe")));
    }

    [Fact]
    public async Task CanRetryAfterFailedCommitLeavesEmptyBuildFolder()
    {
        PrepareOrganizedUpdate();
        string prefix = "App/Runtime-123456789abc";
        Directory.CreateDirectory(Path.Combine(Stage, prefix));
        foreach (string file in Directory.GetFiles(Path.Combine(Stage, "App"))) File.Move(file, Path.Combine(Stage, prefix, Path.GetFileName(file)));
        File.WriteAllText(Path.Combine(Work, "files.json"), JsonSerializer.Serialize(new[] {
            prefix + "/SoundType.dll", prefix + "/SoundType.deps.json", "Documentation/README.md", "SoundType.exe" }));
        using (FileStream locked = new(Path.Combine(Stage, "SoundType.exe"), FileMode.Open, FileAccess.Read, FileShare.None)) Assert.Equal(1, await Run());
        Assert.False(File.Exists(Path.Combine(Install, prefix, "SoundType.dll")));
        Assert.Equal(0, await Run());
        Assert.Equal("new assembly", File.ReadAllText(Path.Combine(Install, prefix, "SoundType.dll")));
    }
}
