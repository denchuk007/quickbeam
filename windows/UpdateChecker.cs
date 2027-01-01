using System.Reflection;
using System.Text.Json;

namespace QuickBeam;

public sealed record UpdateInfo(string LatestTag, string DownloadUrl, string ReleasePageUrl);

public static class UpdateChecker
{
    private const string RepoApiUrl = "https://api.github.com/repos/denchuk007/quickbeam/releases/latest";
    private const string DefaultReleaseUrl = "https://github.com/denchuk007/quickbeam/releases/latest";

    public static Version GetCurrentVersion()
    {
        return Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
    }

    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("QuickBeam-Updater/1.0");
            var json = await http.GetStringAsync(RepoApiUrl, ct);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("tag_name", out var tagEl))
                return null;

            var tag = tagEl.GetString()?.Trim() ?? "";
            var latestVer = ParseVersion(tag);
            var currentVer = GetCurrentVersion();
            if (latestVer == null || CompareSemVer(latestVer, currentVer) <= 0)
                return null;

            var htmlUrl = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? DefaultReleaseUrl : DefaultReleaseUrl;
            var downloadUrl = htmlUrl;

            if (root.TryGetProperty("assets", out var assets))
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    if (name.Equals("QuickBeam-Setup.exe", StringComparison.OrdinalIgnoreCase) &&
                        asset.TryGetProperty("browser_download_url", out var u))
                    {
                        downloadUrl = u.GetString() ?? htmlUrl;
                        break;
                    }
                }
            }

            return new UpdateInfo(tag, downloadUrl, htmlUrl);
        }
        catch
        {
            return null;
        }
    }

    public static Version? ParseVersion(string tag)
    {
        var clean = tag.Trim().TrimStart('v', 'V');
        var dash = clean.IndexOf('-');
        if (dash >= 0) clean = clean[..dash];
        return Version.TryParse(clean, out var v) ? v : null;
    }

    public static int CompareSemVer(Version a, Version b)
    {
        int c = a.Major.CompareTo(b.Major);
        if (c != 0) return c;
        c = Math.Max(0, a.Minor).CompareTo(Math.Max(0, b.Minor));
        if (c != 0) return c;
        return Math.Max(0, a.Build).CompareTo(Math.Max(0, b.Build));
    }
}
