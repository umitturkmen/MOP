using System.Text.Json;

namespace Mop.Core.Updates;

public sealed record ReleaseInfo(string TagName, Version Version, string Url, string? Notes);

public sealed record UpdateCheckResult(bool IsAvailable, ReleaseInfo? Latest, bool Failed);

/// <summary>GitHub Releases API üzerinden yeni MOP sürümünü kontrol eder.</summary>
public static class UpdateChecker
{
    public const string DefaultRepo = "umitturkmen/MOP";

    public static async Task<UpdateCheckResult> CheckAsync(
        Version currentVersion,
        string repo = DefaultRepo,
        HttpClient? httpClient = null,
        CancellationToken cancellationToken = default)
    {
        var disposeClient = httpClient is null;
        var client = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repo}/releases/latest");
            req.Headers.UserAgent.ParseAdd($"MOP/{currentVersion.ToString(3)}");
            req.Headers.Accept.ParseAdd("application/vnd.github+json");

            using var resp = await client.SendAsync(req, cancellationToken);
            if (!resp.IsSuccessStatusCode)
                return new UpdateCheckResult(false, null, Failed: true);

            var json = await resp.Content.ReadAsStringAsync(cancellationToken);
            var release = ParseGitHubRelease(json);
            if (release is null)
                return new UpdateCheckResult(false, null, Failed: true);

            return new UpdateCheckResult(IsNewer(currentVersion, release.Version), release, Failed: false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return new UpdateCheckResult(false, null, Failed: true);
        }
        finally
        {
            if (disposeClient)
                client.Dispose();
        }
    }

    public static ReleaseInfo? ParseGitHubRelease(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;
            if (root.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True)
                return null;
            if (root.TryGetProperty("prerelease", out var pre) && pre.ValueKind == JsonValueKind.True)
                return null;

            var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
            var url = root.TryGetProperty("html_url", out var u) ? u.GetString() : null;
            var body = root.TryGetProperty("body", out var b) ? b.GetString() : null;

            if (string.IsNullOrWhiteSpace(tag) || string.IsNullOrWhiteSpace(url))
                return null;
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return null;
            if (!TryParseVersion(tag, out var version))
                return null;

            return new ReleaseInfo(tag.Trim(), version, url.Trim(), string.IsNullOrWhiteSpace(body) ? null : body.Trim());
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static bool TryParseVersion(string tag, out Version version)
    {
        var clean = tag.Trim().TrimStart('v', 'V');
        var dash = clean.IndexOf('-');
        if (dash > 0)
            clean = clean[..dash];
        return Version.TryParse(clean, out version!);
    }

    public static bool IsNewer(Version current, Version latest)
    {
        var c = new Version(current.Major, Math.Max(0, current.Minor), Math.Max(0, current.Build));
        var l = new Version(latest.Major, Math.Max(0, latest.Minor), Math.Max(0, latest.Build));
        return l > c;
    }
}
