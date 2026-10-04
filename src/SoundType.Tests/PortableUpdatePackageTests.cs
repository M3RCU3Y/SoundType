using System.IO.Compression;
using System.Security.Cryptography;
using SoundType.Core.Services;

namespace SoundType.Tests;

public sealed class PortableUpdatePackageTests : IDisposable
{
    private static readonly string[] OrganizedFiles = ["SoundType.exe", "App/SoundType.dll", "App/SoundType.runtimeconfig.json",
        "App/SoundType.deps.json", "App/hostfxr.dll", "App/hostpolicy.dll", "App/coreclr.dll"];
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SoundType-package-test-" + Guid.NewGuid());
    private string Package(params string[] extra)
    {
        Directory.CreateDirectory(_root);
        string zip = Path.Combine(_root, Guid.NewGuid() + ".zip");
        using ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create);
        foreach (string name in new[] { "SoundType.exe", "SoundType.dll", "SoundType.runtimeconfig.json" }.Concat(extra))
        {
            using StreamWriter writer = new(archive.CreateEntry(name).Open());
            writer.Write("fixture");
        }
        return zip;
    }

    [Fact]
    public void AcceptsCompleteRootPackageAndMatchingChecksum()
    {
        string zip = Package("assets/packs/custom/pack.json");
        Assert.Equal(4, PortableUpdatePackage.Validate(zip).Count);
        string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(zip)));
        PortableUpdatePackage.VerifyChecksum(zip, hash + "  SoundType-win-x64-Release-portable.zip\n");
    }

    private string OrganizedPackage(params string[] extra)
    {
        Directory.CreateDirectory(_root);
        string zip = Path.Combine(_root, Guid.NewGuid() + ".zip");
        using ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create);
        foreach (string name in OrganizedFiles.Concat(extra))
        {
            using StreamWriter writer = new(archive.CreateEntry(name).Open());
            writer.Write("fixture");
        }
        return zip;
    }

    [Fact]
    public void AcceptsOrganizedSelfContainedRelease()
    {
        string zip = OrganizedPackage("Assets/packs/custom/pack.json", "Documentation/README.md");
        Assert.Equal(9, PortableUpdatePackage.Validate(zip).Count);
    }

    [Fact]
    public void AcceptsSeparateBuildRuntime()
    {
        string zip = OrganizedPackage();
        using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Update))
        {
            foreach (string name in OrganizedFiles.Where(name => name.StartsWith("App/")))
            {
                ZipArchiveEntry entry = archive.GetEntry(name)!;
                using (StreamWriter writer = new(archive.CreateEntry(name.Replace("App/", "App/Runtime-123456789abc/")).Open())) writer.Write("fixture");
                entry.Delete();
            }
        }
        Assert.Equal(7, PortableUpdatePackage.Validate(zip).Count);
    }

    [Fact]
    public void RejectsAmbiguousAppRuntime() => Assert.Throws<InvalidDataException>(() =>
        PortableUpdatePackage.Validate(OrganizedPackage("App/Runtime-123456789abc/SoundType.dll")));

    [Theory]
    [InlineData("App/SoundType.dll")]
    [InlineData("App/SoundType.runtimeconfig.json")]
    [InlineData("App/SoundType.deps.json")]
    [InlineData("App/hostfxr.dll")]
    [InlineData("App/hostpolicy.dll")]
    [InlineData("App/coreclr.dll")]
    public void RejectsIncompleteOrganizedRuntime(string missing)
    {
        string zip = OrganizedPackage();
        using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Update)) archive.GetEntry(missing)!.Delete();
        Assert.Throws<InvalidDataException>(() => PortableUpdatePackage.Validate(zip));
    }

    [Fact]
    public void RejectsLooseFilesInOrganizedRelease() => Assert.Throws<InvalidDataException>(() =>
        PortableUpdatePackage.Validate(OrganizedPackage("loose.dll")));

    [Theory]
    [InlineData("../escape")]
    [InlineData("/absolute")]
    [InlineData("C:/drive")]
    [InlineData("assets/../escape")]
    [InlineData("assets/file:stream")]
    [InlineData("assets/CON.txt")]
    [InlineData("assets/trailing.")]
    [InlineData("assets//empty")]
    [InlineData("SOUNDTYPE.EXE")]
    public void RejectsUnsafeOrDuplicatePaths(string path) =>
        Assert.Throws<InvalidDataException>(() => PortableUpdatePackage.Validate(Package(path)));

    [Fact]
    public void RejectsFileDirectoryConflict() => Assert.Throws<InvalidDataException>(() => PortableUpdatePackage.Validate(Package("assets", "assets/file")));

    [Fact]
    public void RejectsIncompletePackage()
    {
        string zip = Package();
        using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Update)) archive.GetEntry("SoundType.dll")!.Delete();
        Assert.Throws<InvalidDataException>(() => PortableUpdatePackage.Validate(zip));
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000000")]
    public void RejectsInvalidChecksum(string checksum) => Assert.Throws<InvalidDataException>(() => PortableUpdatePackage.VerifyChecksum(Package(), checksum));

    [Theory]
    [InlineData("http://github.com/M3RCU3Y/SoundType/releases/download/v2/file")]
    [InlineData("https://github.com.evil.test/M3RCU3Y/SoundType/releases/download/v2/file")]
    [InlineData("https://github.com/other/SoundType/releases/download/v2/file")]
    [InlineData("https://github.com/M3RCU3Y/SoundType/releases/download/v2/file?redirect=evil")]
    public void RejectsUnofficialAssetUrls(string url) => Assert.False(GitHubUpdateChecker.IsTrustedAssetUrl(url));

    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
}
