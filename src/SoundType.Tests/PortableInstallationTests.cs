using SoundType.Core.Services;

namespace SoundType.Tests;

public sealed class PortableInstallationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SoundType layout " + Guid.NewGuid());

    [Fact]
    public void ResolvesOrganizedReleaseWithSpacesAndTrailingSeparator()
    {
        string app = Path.Combine(_root, "App");
        Directory.CreateDirectory(app);
        File.WriteAllText(Path.Combine(app, "SoundType.dll"), "assembly");
        File.WriteAllText(Path.Combine(_root, "SoundType.exe"), "apphost");
        Assert.Equal(_root, PortableInstallation.ResolveRootDirectory(app + Path.DirectorySeparatorChar));
    }

    [Fact]
    public void KeepsFlatReleaseAndSourceBuildPaths()
    {
        Assert.Equal(_root, PortableInstallation.ResolveRootDirectory(_root));
        string source = Path.Combine(_root, "bin", "Debug", "net8.0-windows");
        Assert.Equal(source, PortableInstallation.ResolveRootDirectory(source));
    }

    [Fact]
    public void ResolvesBuildRuntimeUnderApp()
    {
        string runtime = Path.Combine(_root, "App", "Runtime-123456789abc");
        Directory.CreateDirectory(runtime);
        File.WriteAllText(Path.Combine(runtime, "SoundType.dll"), "assembly");
        File.WriteAllText(Path.Combine(_root, "SoundType.exe"), "apphost");
        Assert.Equal(_root, PortableInstallation.ResolveRootDirectory(runtime));
    }

    [Fact]
    public void DoesNotMistakeUnrelatedAppFolderForRelease()
    {
        string app = Path.Combine(_root, "App");
        Directory.CreateDirectory(app);
        File.WriteAllText(Path.Combine(app, "SoundType.dll"), "assembly");
        Assert.Equal(app, PortableInstallation.ResolveRootDirectory(app));
    }

    [Fact]
    public void PreservesVolumeRoot() => Assert.Equal(Path.GetPathRoot(_root),
        PortableInstallation.ResolveRootDirectory(Path.GetPathRoot(_root)!));

    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
}
