using System.Net;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using SoundType.Core.Services;

// Run from the repository root. This checks the already-built, self-contained
// package. It never starts the launcher, contacts GitHub or touches AppData.
try
{
    var options = args.ToList();
    bool install = options.Remove("--install");
    bool live = options.Remove("--live");
    if (live && install)
        throw new ArgumentException("Run --install offline. Live verification never executes downloaded code.");
    var project = XDocument.Load("src/SoundType.App/SoundType.App.csproj");
    Version expected = options.ToArray() switch
    {
        [] => Version.Parse(project.Descendants("Version").Single().Value),
        ["--version", var value] => Version.Parse(value),
        _ => throw new ArgumentException("Usage: [--version 1.2.0] [--install | --live]")
    };

    string artifacts = Path.GetFullPath("artifacts");
    string publish = Path.Combine(artifacts, "publish", "SoundType");
    string scratch = Path.Combine(artifacts, "release-verifier", Guid.NewGuid().ToString("N"));
    string work = Path.Combine(scratch, "update");
    string payload = Path.Combine(work, "payload");
    Directory.CreateDirectory(scratch);
    try
    {
        using var client = live ? new HttpClient() : new HttpClient(new LocalRelease(artifacts, expected));
        var checker = new GitHubUpdateChecker(client);
        var update = await checker.CheckLatestReleaseAsync(new Version(0, 0, 0));
        if (!update.UpdateAvailable || update.PortableZipUrl is null || update.PortableChecksumUrl is null ||
            update.LatestTag != $"v{expected}")
            throw new InvalidDataException($"Expected v{expected}. Updater reported: {update.StatusMessage}");
        var current = await checker.CheckLatestReleaseAsync(expected);
        if (!current.CheckSucceeded || current.LatestTag != update.LatestTag || current.NewerReleaseAvailable)
            throw new InvalidDataException("The updater did not recognize the current version.");

        // The production path enforces the download limits, checksum, archive
        // safety, version and extraction rules and writes the installer manifest.
        await new PortableUpdateDownload(client).PrepareAsync(
            update.PortableZipUrl, update.PortableChecksumUrl, work, expected);
        if (live && !Digest(Path.Combine(work, "update.zip")).SequenceEqual(
                Digest(Path.Combine(artifacts, "SoundType-win-x64-Release-portable.zip"))))
            throw new InvalidDataException("GitHub ZIP differs from the local release archive.");
        Console.WriteLine($"v{expected} passed {(live ? "live" : "offline")} discovery, download, checksum and staging.");
        int count = VerifyTree(payload, publish);
        Console.WriteLine($"All {count} staged files match the launch folder.");

        VerifyTree("assets/packs", Path.Combine(payload, "Assets", "packs"));
        VerifyTree("assets/sounds", Path.Combine(payload, "Assets", "sounds"));
        int packs = Directory.GetFiles(Path.Combine(payload, "Assets", "packs"), "pack.json", SearchOption.AllDirectories).Length;
        if (packs == 0) throw new InvalidDataException("No pack manifests.");
        foreach (string doc in new[] { "README.md", "LICENSE", "PRIVACY.md", "THIRD_PARTY_NOTICES.md", "CHANGELOG.md" })
            if (new FileInfo(Path.Combine(payload, "Documentation", doc)).Length == 0)
                throw new InvalidDataException($"Empty release document: {doc}.");
        Console.WriteLine($"Source assets match, including {packs} pack manifests. Release documents are present.");

        VerifyLauncher(payload);
        if (install)
        {
            // Reuse the verified payload for two disposable installation targets.
            await UpgradeCheck.RunAsync(scratch, work, rollback: true);
            await UpgradeCheck.RunAsync(scratch, work, rollback: false);
            VerifyTree(payload, Path.Combine(scratch, "upgrade", "prior install"), UpgradeCheck.CustomFiles.Keys);
            Console.WriteLine("All installed files match the verified payload.");
        }
    }
    finally
    {
        // scratch is a new, uniquely named child of artifacts/release-verifier.
        Directory.Delete(scratch, recursive: true);
    }
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Release verification failed: {ex.Message}");
    return 1;
}

static byte[] Digest(string file)
{
    using var input = File.OpenRead(file);
    return SHA256.HashData(input);
}

static int VerifyTree(string source, string destination, IEnumerable<string>? customFiles = null)
{
    var relative = Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
        .Select(path => Path.GetRelativePath(source, path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    int count = relative.Count;
    foreach (string file in Directory.EnumerateFiles(destination, "*", SearchOption.AllDirectories))
    {
        string name = Path.GetRelativePath(destination, file);
        if (customFiles?.Contains(name.Replace('\\', '/')) == true) continue;
        if (!relative.Remove(name)) throw new InvalidDataException($"Unexpected file: {file}");
        if (!Digest(file).SequenceEqual(Digest(Path.Combine(source, name))))
            throw new InvalidDataException($"Contents differ: {file}");
    }
    if (relative.Count != 0) throw new InvalidDataException($"Missing file in {destination}: {relative.First()}");
    return count;
}

static void VerifyLauncher(string payload)
{
    string assembly = Directory.GetFiles(Path.Combine(payload, "App"), "SoundType.dll", SearchOption.AllDirectories).Single();
    string relative = $"App/Runtime-{Convert.ToHexStringLower(Digest(assembly))[..12]}/SoundType.dll";
    var exe = File.ReadAllBytes(Path.Combine(payload, "SoundType.exe")).AsSpan();
    if (!Path.GetRelativePath(payload, assembly).Replace('\\', '/').Equals(relative, StringComparison.Ordinal) ||
        exe.IndexOf(Encoding.UTF8.GetBytes(relative + "\0")) < 0 ||
        PortableInstallation.ResolveRootDirectory(Path.GetDirectoryName(assembly)!) != payload)
        throw new InvalidDataException("The portable launcher and runtime folder disagree.");

    // Each ICO image is stored as a separate native resource in the apphost.
    var icon = File.ReadAllBytes("src/SoundType.App/Assets/SoundType.ico").AsSpan();
    if (!icon.SequenceEqual(File.ReadAllBytes(Path.Combine(payload, "Assets", "SoundType.ico"))))
        throw new InvalidDataException("The packaged tray icon differs from the application icon.");
    int frames = BitConverter.ToUInt16(icon[4..]);
    if (frames == 0 || BitConverter.ToUInt32(icon) != 0x00010000)
        throw new InvalidDataException("Invalid SoundType.ico header.");
    for (int i = 0; i < frames; i++)
    {
        var entry = icon.Slice(6 + i * 16, 16);
        int length = BitConverter.ToInt32(entry[8..]);
        int offset = BitConverter.ToInt32(entry[12..]);
        if (length == 0 || exe.IndexOf(icon.Slice(offset, length)) < 0)
            throw new InvalidDataException($"Icon frame {i + 1} is missing from SoundType.exe.");
    }

    // Read metadata directly without loading or executing the packaged assembly.
    using var input = File.OpenRead(assembly);
    using var pe = new PEReader(input);
    var metadata = pe.GetMetadataReader();
    var resource = metadata.ManifestResources.Select(metadata.GetManifestResource)
        .Single(r => metadata.GetString(r.Name) == "SoundType.InstallUpdate.ps1" && r.Implementation.IsNil);
    int rva = checked(pe.PEHeaders.CorHeader!.ResourcesDirectory.RelativeVirtualAddress + (int)resource.Offset);
    var reader = pe.GetSectionData(rva).GetReader();
    if (!reader.ReadBytes(reader.ReadInt32()).SequenceEqual(File.ReadAllBytes(UpgradeCheck.Installer)))
        throw new InvalidDataException("The embedded updater script differs from the repository copy.");
    Console.WriteLine($"Verified launcher binding, {frames} icon frames and embedded updater.");
}

// No network fallback. Only the two exact local release artifacts can be opened.
sealed class LocalRelease(string artifacts, Version version) : HttpMessageHandler
{
    private const string Name = "SoundType-win-x64-Release-portable";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string tag = $"v{version}";
        string prefix = $"{GitHubUpdateChecker.ReleasesUrl}/download/{tag}/";
        string[] names = [Name + ".zip", Name + ".sha256"];
        string? uri = request.RequestUri?.AbsoluteUri;
        HttpContent content;
        if (uri == GitHubUpdateChecker.LatestReleaseApiUrl)
            content = new StringContent(JsonSerializer.Serialize(new
            {
                tag_name = tag, assets = names.Select(name => new { name, browser_download_url = prefix + name })
            }));
        else
        {
            string file = names.Single(name => uri == prefix + name);
            content = new StreamContent(File.OpenRead(Path.Combine(artifacts, file)));
        }
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }
}
