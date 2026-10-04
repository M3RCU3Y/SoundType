using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SoundType.Core.Services;

public sealed class GitHubUpdateChecker(HttpClient? httpClient = null)
{
    public const string LatestReleaseApiUrl = "https://api.github.com/repos/M3RCU3Y/SoundType/releases/latest";
    public const string ReleasesUrl = "https://github.com/M3RCU3Y/SoundType/releases";

    private static readonly HttpClient DefaultClient = CreateHttpClient();
    private readonly HttpClient _httpClient = httpClient ?? DefaultClient;

    public async Task<UpdateCheckResult> CheckLatestReleaseAsync(Version currentVersion, CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, LatestReleaseApiUrl);
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("SoundType", "1.0"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return UpdateCheckResult.Unavailable(ReleasesUrl);
            }

            await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            GitHubRelease? release = await JsonSerializer.DeserializeAsync<GitHubRelease>(
                stream,
                JsonOptions,
                cancellationToken);

            if (release is null || string.IsNullOrWhiteSpace(release.TagName) || release.Draft || release.Prerelease || release.TagName.Contains('-'))
            {
                return UpdateCheckResult.Unavailable(ReleasesUrl);
            }

            Version? latestVersion = ParseReleaseVersion(release.TagName);
            string releaseUrl = IsTrustedReleaseUrl(release.HtmlUrl) ? release.HtmlUrl! : ReleasesUrl;
            string? portableZipUrl = ResolvePortableZipUrl(release.Assets);
            string? portableChecksumUrl = ResolvePortableChecksumUrl(release.Assets);
            if (latestVersion is null)
            {
                return UpdateCheckResult.Unavailable(releaseUrl, release.TagName);
            }

            bool newerRelease = latestVersion.CompareTo(NormalizeVersion(currentVersion)) > 0;
            bool updateAvailable = newerRelease &&
                !string.IsNullOrWhiteSpace(portableZipUrl) &&
                !string.IsNullOrWhiteSpace(portableChecksumUrl) &&
                portableChecksumUrl == portableZipUrl[..^4] + ".sha256";
            return new UpdateCheckResult(true, updateAvailable, release.TagName, releaseUrl, portableZipUrl, portableChecksumUrl)
            {
                NewerReleaseAvailable = newerRelease,
                LatestVersion = latestVersion
            };
        }
        catch (Exception ex) when ((ex is HttpRequestException or IOException or TaskCanceledException or JsonException or NotSupportedException) && !cancellationToken.IsCancellationRequested)
        {
            return UpdateCheckResult.Unavailable(ReleasesUrl);
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static HttpClient CreateHttpClient()
    {
        HttpClient client = new();
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SoundType", "1.0"));
        client.Timeout = TimeSpan.FromSeconds(6);
        return client;
    }

    private static Version? ParseReleaseVersion(string tagName)
    {
        string candidate = tagName.Trim();
        if (candidate.StartsWith('v') || candidate.StartsWith('V'))
        {
            candidate = candidate[1..];
        }

        int suffixStart = candidate.IndexOfAny(['-', '+']);
        if (suffixStart >= 0)
        {
            candidate = candidate[..suffixStart];
        }

        return Version.TryParse(candidate, out Version? version)
            ? NormalizeVersion(version)
            : null;
    }

    private static Version NormalizeVersion(Version version) =>
        new(
            Math.Max(version.Major, 0),
            Math.Max(version.Minor, 0),
            Math.Max(version.Build, 0),
            Math.Max(version.Revision, 0));

    private static string? ResolvePortableZipUrl(IReadOnlyList<GitHubReleaseAsset>? assets) =>
        ResolveAssetUrl(assets, "SoundType-win-x64-Release-portable.zip");

    private static string? ResolvePortableChecksumUrl(IReadOnlyList<GitHubReleaseAsset>? assets) =>
        ResolveAssetUrl(assets, "SoundType-win-x64-Release-portable.sha256");

    private static string? ResolveAssetUrl(IReadOnlyList<GitHubReleaseAsset>? assets, string suffix) =>
        assets?
            .Where(asset => asset is not null)
            .Select(asset => new
            {
                Name = asset.Name ?? "",
                Url = asset.BrowserDownloadUrl ?? ""
            })
            .Where(asset =>
                IsTrustedAssetUrl(asset.Url) &&
                asset.Name.Equals(suffix, StringComparison.OrdinalIgnoreCase) &&
                new Uri(asset.Url).AbsolutePath.EndsWith("/" + asset.Name, StringComparison.OrdinalIgnoreCase))
            .Select(asset => asset.Url)
            .FirstOrDefault();

    public static bool IsTrustedAssetUrl(string? url) => IsTrustedReleaseUrl(url) &&
        new Uri(url!).AbsolutePath.StartsWith("/M3RCU3Y/SoundType/releases/download/", StringComparison.OrdinalIgnoreCase);

    private static bool IsTrustedReleaseUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme == "https" &&
        uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) && uri.IsDefaultPort &&
        string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) &&
        (uri.AbsolutePath.Equals("/M3RCU3Y/SoundType/releases", StringComparison.OrdinalIgnoreCase) ||
         uri.AbsolutePath.StartsWith("/M3RCU3Y/SoundType/releases/", StringComparison.OrdinalIgnoreCase));

    private sealed class GitHubRelease
    {
        public bool Draft { get; set; }
        public bool Prerelease { get; set; }
        [JsonPropertyName("tag_name")]
        public string? TagName { get; set; }

        [JsonPropertyName("html_url")]
        public string? HtmlUrl { get; set; }

        [JsonPropertyName("assets")]
        public List<GitHubReleaseAsset> Assets { get; set; } = [];
    }

    private sealed class GitHubReleaseAsset
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("browser_download_url")]
        public string? BrowserDownloadUrl { get; set; }
    }
}

public sealed record UpdateCheckResult(
    bool CheckSucceeded,
    bool UpdateAvailable,
    string? LatestTag,
    string ReleaseUrl,
    string? PortableZipUrl,
    string? PortableChecksumUrl)
{
    public bool NewerReleaseAvailable { get; init; }
    public Version? LatestVersion { get; init; }
    public string StatusMessage => !CheckSucceeded ? "Could not check. Click to retry." :
        UpdateAvailable ? $"Version {LatestTag} is available" :
        NewerReleaseAvailable ? "A new release is being prepared. Try again shortly." : "You’re up to date";
    public static UpdateCheckResult Unavailable(string releaseUrl, string? latestTag = null) =>
        new(false, false, latestTag, releaseUrl, null, null);
}
