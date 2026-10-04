using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using SoundType.Core.Services;

namespace SoundType.Tests;

public sealed class PortableUpdateDownloadTests : IDisposable
{
    private const string ZipUrl = "https://github.com/M3RCU3Y/SoundType/releases/download/v1.0.0/SoundType-win-x64-Release-portable.zip";
    private const string ChecksumUrl = "https://github.com/M3RCU3Y/SoundType/releases/download/v1.0.0/SoundType-win-x64-Release-portable.sha256";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SoundType download " + Guid.NewGuid());
    private static readonly Version Version = typeof(PortableUpdatePackage).Assembly.GetName().Version!;

    private static byte[] Package()
    {
        using MemoryStream bytes = new();
        using (ZipArchive archive = new(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (string name in new[] { "SoundType.exe", "App/SoundType.runtimeconfig.json", "App/SoundType.deps.json",
                "App/hostfxr.dll", "App/hostpolicy.dll", "App/coreclr.dll", "Assets/packs/test/pack.json" })
            {
                using StreamWriter writer = new(archive.CreateEntry(name).Open());
                writer.Write("fixture");
            }
            using Stream assembly = archive.CreateEntry("App/SoundType.dll").Open();
            assembly.Write(File.ReadAllBytes(typeof(PortableUpdatePackage).Assembly.Location));
        }
        return bytes.ToArray();
    }

    private sealed class DownloadHandler(byte[] package, string? checksum = null, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = request.RequestUri!.AbsolutePath.EndsWith(".zip")
                ? new ByteArrayContent(package)
                : new StringContent(checksum ?? Convert.ToHexString(SHA256.HashData(package)) + "  SoundType-win-x64-Release-portable.zip", Encoding.UTF8) });
    }

    private sealed class ImmediateProgress : IProgress<string>
    {
        public List<string> Messages { get; } = [];
        public void Report(string value) => Messages.Add(value);
    }

    [Fact]
    public async Task DownloadsVerifiesVersionAndStagesOrganizedPackage()
    {
        using HttpClient client = new(new DownloadHandler(Package()));
        ImmediateProgress progress = new();
        await new PortableUpdateDownload(client).PrepareAsync(ZipUrl, ChecksumUrl, _root, Version, progress);
        Assert.True(File.Exists(Path.Combine(_root, "payload", "App", "SoundType.dll")));
        Assert.Contains("Assets/packs/test/pack.json", File.ReadAllText(Path.Combine(_root, "files.json")));
        Assert.Contains(progress.Messages, message => message.Contains("100%"));
        Assert.Contains("Verifying update…", progress.Messages);
    }

    [Fact]
    public async Task RejectsDamagedDownloadBeforeExtracting()
    {
        using HttpClient client = new(new DownloadHandler(Package(), new string('0', 64)));
        InvalidDataException failure = await Assert.ThrowsAsync<InvalidDataException>(() => new PortableUpdateDownload(client).PrepareAsync(ZipUrl, ChecksumUrl, _root, Version));
        Assert.True(PortableUpdateFailures.IsRecoverable(failure));
        Assert.False(Directory.Exists(Path.Combine(_root, "payload")));
        Assert.False(File.Exists(Path.Combine(_root, "files.json")));
    }

    [Fact]
    public async Task RejectsPackageVersionDifferentFromRelease()
    {
        using HttpClient client = new(new DownloadHandler(Package()));
        await Assert.ThrowsAsync<InvalidDataException>(() => new PortableUpdateDownload(client).PrepareAsync(ZipUrl, ChecksumUrl, _root, new Version(99, 0)));
        Assert.False(File.Exists(Path.Combine(_root, "files.json")));
    }

    [Fact]
    public async Task RejectsOversizedChecksum()
    {
        using HttpClient client = new(new DownloadHandler(Package(), new string('A', 5000)));
        await Assert.ThrowsAsync<InvalidDataException>(() => new PortableUpdateDownload(client).PrepareAsync(ZipUrl, ChecksumUrl, _root, Version));
    }

    [Fact]
    public async Task HandlesDownloadHttpFailureWithoutStaging()
    {
        using HttpClient client = new(new DownloadHandler(Package(), status: HttpStatusCode.NotFound));
        await Assert.ThrowsAsync<HttpRequestException>(() => new PortableUpdateDownload(client).PrepareAsync(ZipUrl, ChecksumUrl, _root, Version));
        Assert.False(File.Exists(Path.Combine(_root, "files.json")));
    }

    [Fact]
    public async Task CancellationDoesNotStageOrHandoff()
    {
        using HttpClient client = new(new DownloadHandler(Package()));
        using CancellationTokenSource cancel = new();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new PortableUpdateDownload(client).PrepareAsync(ZipUrl, ChecksumUrl, _root, Version, cancellationToken: cancel.Token));
        Assert.False(File.Exists(Path.Combine(_root, "files.json")));
    }

    private sealed class PausingStream : MemoryStream
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _first = true;
        public PausingStream(byte[] bytes) : base(bytes) { }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_first)
            {
                _first = false;
                int count = await base.ReadAsync(buffer[..Math.Min(10, buffer.Length)], cancellationToken);
                Started.SetResult();
                return count;
            }
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }

    private sealed class PausingHandler(PausingStream stream) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) });
    }

    [Fact]
    public async Task CancellationDuringTransferStopsBeforeStaging()
    {
        using PausingStream stream = new(Package());
        using HttpClient client = new(new PausingHandler(stream));
        using CancellationTokenSource cancel = new();
        Task download = new PortableUpdateDownload(client).PrepareAsync(ZipUrl, ChecksumUrl, _root, Version, cancellationToken: cancel.Token);
        await stream.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancel.Cancel();
        OperationCanceledException cancellation = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => download);
        Assert.False(PortableUpdateFailures.IsRecoverable(cancellation));
        Assert.False(File.Exists(Path.Combine(_root, "files.json")));
        Assert.False(Directory.Exists(Path.Combine(_root, "payload")));
    }

    [Fact]
    public async Task RejectsUnofficialDownloadBeforeMakingRequests()
    {
        using HttpClient client = new(new DownloadHandler([]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new PortableUpdateDownload(client).PrepareAsync("https://evil.example/update.zip", ChecksumUrl, _root, Version));
        Assert.False(Directory.Exists(_root));
    }

    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
}
