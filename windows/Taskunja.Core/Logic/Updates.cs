using System.Text.Json;

namespace Taskunja.Core.Logic;

/// <summary>A downloadable release that is newer than the running app.</summary>
public sealed record AppRelease(string Version, string DownloadUrl, long Size);

/// <summary>Release lookup on GitHub (no API key needed: one request per app start is far below the limit).</summary>
public static class Updates
{
    public const string LatestReleaseUrl = "https://api.github.com/repos/marvinramm/taskunja/releases/latest";

    /// <summary>True when <paramref name="candidate"/> ("0.6.0" or "v0.6.0") is a higher version than <paramref name="current"/>.</summary>
    public static bool IsNewer(string candidate, string current)
    {
        static int[] Parts(string v) => v.Trim().TrimStart('v', 'V').Split('-')[0].Split('.')
            .Select(p => int.TryParse(p, out var n) ? n : 0).ToArray();
        var a = Parts(candidate);
        var b = Parts(current);
        for (var i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            var x = i < a.Length ? a[i] : 0;
            var y = i < b.Length ? b[i] : 0;
            if (x != y) return x > y;
        }
        return false;
    }

    /// <summary>
    /// Reads a GitHub "latest release" response and picks the Windows setup for <paramref name="arch"/> ("x64" or "arm64").
    /// Returns null when the release has no matching installer.
    /// </summary>
    public static AppRelease? ParseWindowsRelease(string json, string arch)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("tag_name", out var tag) || tag.GetString() is not { Length: > 0 } tagName) return null;
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
        var prefix = $"Taskunja-Setup-{arch}-";
        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
            var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "";
            var size = asset.TryGetProperty("size", out var s) && s.TryGetInt64(out var len) ? len : 0;
            if (url.Length > 0) return new AppRelease(tagName.TrimStart('v', 'V'), url, size);
        }
        return null;
    }
}
