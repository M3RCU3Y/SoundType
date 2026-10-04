using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace SoundType.Core.Services;

public sealed class PortableUpdateDownload(HttpClient httpClient)
{
    public async Task PrepareAsync(string zipUrl, string checksumUrl, string workDirectory, Version expectedVersion,
        IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        if (!GitHubUpdateChecker.IsTrustedAssetUrl(zipUrl) || !GitHubUpdateChecker.IsTrustedAssetUrl(checksumUrl) ||
            !zipUrl.EndsWith(".zip", StringComparison.Ordinal) || checksumUrl != zipUrl[..^4] + ".sha256")
            throw new InvalidOperationException("The update assets are not a matching official release.");
        Directory.CreateDirectory(workDirectory);
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(10));
        CancellationToken token = deadline.Token;
        try
        {
            string zipPath = Path.Combine(workDirectory, "update.zip");
            progress?.Report("Downloading update…");
            using (HttpResponseMessage response = await httpClient.GetAsync(zipUrl, HttpCompletionOption.ResponseHeadersRead, token))
            {
                response.EnsureSuccessStatusCode();
                long? length = response.Content.Headers.ContentLength;
                if (length > PortableUpdatePackage.MaxDownloadBytes) throw new InvalidDataException("The update download is too large.");
                await using Stream source = await response.Content.ReadAsStreamAsync(token);
                await using FileStream destination = File.Create(zipPath);
                byte[] buffer = new byte[81920];
                long total = 0;
                int lastPercent = -1;
                int count;
                while ((count = await source.ReadAsync(buffer, token)) > 0)
                {
                    total += count;
                    if (total > PortableUpdatePackage.MaxDownloadBytes) throw new InvalidDataException("The update download is too large.");
                    await destination.WriteAsync(buffer.AsMemory(0, count), token);
                    if (length is > 0)
                    {
                        int percent = (int)Math.Min(100, total * 100 / length.Value);
                        if (percent != lastPercent) { progress?.Report($"Downloading update… {percent}%"); lastPercent = percent; }
                    }
                }
            }
            progress?.Report("Verifying update…");
            using HttpResponseMessage checksumResponse = await httpClient.GetAsync(checksumUrl, HttpCompletionOption.ResponseHeadersRead, token);
            checksumResponse.EnsureSuccessStatusCode();
            if (checksumResponse.Content.Headers.ContentLength > 4096) throw new InvalidDataException("The update checksum is invalid.");
            await using Stream checksumSource = await checksumResponse.Content.ReadAsStreamAsync(token);
            using MemoryStream checksumBytes = new();
            byte[] checksumBuffer = new byte[4097];
            int checksumCount;
            while ((checksumCount = await checksumSource.ReadAsync(checksumBuffer, token)) > 0)
            {
                if (checksumBytes.Length + checksumCount > 4096) throw new InvalidDataException("The update checksum is invalid.");
                checksumBytes.Write(checksumBuffer, 0, checksumCount);
            }
            await Task.Run(() =>
            {
                PortableUpdatePackage.VerifyChecksum(zipPath, Encoding.UTF8.GetString(checksumBytes.ToArray()));
                IReadOnlyList<string> files = PortableUpdatePackage.Validate(zipPath);
                PortableUpdatePackage.VerifyVersion(zipPath, expectedVersion);
                token.ThrowIfCancellationRequested();
                ZipFile.ExtractToDirectory(zipPath, Path.Combine(workDirectory, "payload"));
                token.ThrowIfCancellationRequested();
                File.WriteAllText(Path.Combine(workDirectory, "files.json"), JsonSerializer.Serialize(files));
            }, token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The update download took too long. Check your connection and try again.");
        }
    }
}
