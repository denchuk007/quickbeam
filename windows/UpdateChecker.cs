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

    public static async Task<string> DownloadInstallerAsync(
        UpdateInfo info,
        Action<int>? onProgress = null,
        CancellationToken ct = default)
    {
        var destPath = Path.Combine(Path.GetTempPath(), $"QuickBeam-Setup-{info.LatestTag}.exe");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("QuickBeam-Updater/1.0");
        using var resp = await http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();

        var total = resp.Content.Headers.ContentLength ?? -1L;
        await using var input = await resp.Content.ReadAsStreamAsync(ct);
        await using (var output = File.Create(destPath))
        {
            var buf = new byte[64 * 1024];
            long readTotal = 0;
            int lastPct = -1;
            while (true)
            {
                int n = await input.ReadAsync(buf, ct);
                if (n == 0) break;
                await output.WriteAsync(buf.AsMemory(0, n), ct);
                readTotal += n;
                if (total > 0)
                {
                    int pct = (int)Math.Clamp(readTotal * 100L / total, 0, 100);
                    if (pct != lastPct)
                    {
                        lastPct = pct;
                        onProgress?.Invoke(pct);
                    }
                }
            }
        }
        return destPath;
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
