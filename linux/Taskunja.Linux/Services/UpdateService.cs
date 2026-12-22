using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace Taskunja.App.Services;

/// <summary>
/// Looks for a newer release on GitHub and offers it in a single notification. An AppImage is replaced in place
/// and restarted; for .deb and .rpm (which need the package manager) the download page is opened.
/// </summary>
public sealed class UpdateService(AppServices app)
{
    private const string LatestReleaseUrl = "https://api.github.com/repos/marvinramm/taskunja/releases/latest";
    private const string ReleasesPage = "https://github.com/marvinramm/taskunja/releases/latest";

    private static readonly HttpClient Http = CreateClient();
    private int _checked;
    private long _lastCheckTicks;
    private int _installing;
    private Release? _latest;

    /// <param name="Url">AppImage for this architecture.</param>
    internal sealed record Release(Version Version, string Tag, string? Url, string? Sha256);

    private static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Taskunja-Linux");
        return http;
    }

    public static Version Current => typeof(UpdateService).Assembly.GetName().Version ?? new Version(0, 0);

    /// <summary>Running from an AppImage in a folder the user can write to.</summary>
    public static bool CanInstall
    {
        get
        {
            if (LinuxPaths.AppImage is not { } image) return false;
            try
            {
                var probe = Path.Combine(Path.GetDirectoryName(image)!, $".taskunja-{Environment.ProcessId}");
                using (File.Create(probe, 1, FileOptions.DeleteOnClose)) { }
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        }
    }

    /// <summary>Newer version found by the last check ("0.7.0"), or null.</summary>
    public string? AvailableVersion => _latest is { } r && r.Version > Current ? r.Version.ToString(3) : null;

    public static string AvailableText(string version) => L.F(CanInstall ? "update_available_text" : "lnx_update_text", version);
    public static string InstallText => L.S(CanInstall ? "update_install" : "lnx_update_page");

    /// <summary>Starts the automatic check: shortly after launch and then every few hours.</summary>
    public void StartChecking()
    {
        if (Program.Demo || Interlocked.Exchange(ref _checked, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(8)).ConfigureAwait(false);
            await CheckAndNotifyAsync().ConfigureAwait(false);
            using var timer = new PeriodicTimer(TimeSpan.FromHours(6));
            while (await timer.WaitForNextTickAsync().ConfigureAwait(false)) await CheckAndNotifyAsync().ConfigureAwait(false);
        });
    }

    /// <summary>The window was opened again: check if the last check is a while ago.</summary>
    public void CheckSoon()
    {
        if (Program.Demo || _checked == 0) return;
        if (DateTime.UtcNow - new DateTime(Interlocked.Read(ref _lastCheckTicks), DateTimeKind.Utc) < TimeSpan.FromMinutes(30)) return;
        _ = Task.Run(CheckAndNotifyAsync);
    }

    private async Task CheckAndNotifyAsync()
    {
        if (!app.Settings.Current.CheckUpdates) return;
        Interlocked.Exchange(ref _lastCheckTicks, DateTime.UtcNow.Ticks);
        try
        {
            var version = await CheckNowAsync().ConfigureAwait(false);
            if (version is null || app.Settings.Current.NotifiedUpdate == version) return;
            // Only remember the version once the notification really appeared.
            if (await app.Reminders.ShowUpdateAsync(AvailableText(version), InstallText).ConfigureAwait(false))
                app.Settings.Update(s => s.NotifiedUpdate = version);
        }
        catch (Exception) { /* offline or GitHub unreachable: try again later */ }
    }

    /// <summary>Asks GitHub for the newest release; returns its version when it is newer than this app.</summary>
    public async Task<string?> CheckNowAsync()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUrl);
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await Http.SendAsync(req).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        _latest = Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(false), RuntimeInformation.ProcessArchitecture);
        return AvailableVersion;
    }

    /// <summary>Replaces the AppImage and restarts, or opens the download page.</summary>
    public async Task InstallAsync()
    {
        if (Interlocked.Exchange(ref _installing, 1) == 1) return;
        try
        {
            if (_latest is null) await CheckNowAsync().ConfigureAwait(false);
            if (_latest is not { Url: { } url, Sha256: { } expected } release || !CanInstall)
            {
                LinuxPaths.Open(ReleasesPage);
                return;
            }
            app.Reminders.ShowInfo(L.F("update_downloading", release.Version.ToString(3)));

            var image = LinuxPaths.AppImage!;
            var download = image + ".new"; // same folder, so the final move is atomic
            try
            {
                using (var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    resp.EnsureSuccessStatusCode();
                    await using var file = File.Create(download);
                    await resp.Content.CopyToAsync(file).ConfigureAwait(false);
                }
                await using (var file = File.OpenRead(download))
                {
                    var actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(file).ConfigureAwait(false));
                    if (actual != expected) throw new InvalidDataException("SHA-256 mismatch");
                }
                File.SetUnixFileMode(download, File.GetUnixFileMode(image));
                File.Move(download, image, overwrite: true);
            }
            finally { File.Delete(download); }

            // The new process waits for the single instance lock until this one has ended.
            var start = new ProcessStartInfo("/bin/sh") { ArgumentList = { "-c", "sleep 1; exec \"$0\"", image } };
            foreach (var v in new[] { "APPIMAGE", "APPDIR", "ARGV0", "OWD" }) start.Environment.Remove(v);
            Process.Start(start)?.Dispose();
            Avalonia.Threading.Dispatcher.UIThread.Post(() => App.Current?.Quit());
        }
        catch (Exception ex)
        {
            app.Reminders.ShowInfo(L.F("update_failed", AppServices.ErrorText(ex)));
        }
        finally
        {
            Interlocked.Exchange(ref _installing, 0);
        }
    }

    internal static Release Parse(string json, Architecture architecture)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        var suffix = architecture == Architecture.Arm64 ? "-aarch64.AppImage" : "-x86_64.AppImage";
        string? url = null, sha = null;
        if (root.TryGetProperty("assets", out var assets))
        {
            foreach (var asset in assets.EnumerateArray())
            {
                if (asset.GetProperty("name").GetString()?.EndsWith(suffix, StringComparison.Ordinal) != true) continue;
                var link = asset.GetProperty("browser_download_url").GetString();
                if (link is not null && link.StartsWith("https://github.com/", StringComparison.Ordinal)) url = link;
                if (asset.TryGetProperty("digest", out var d) && d.GetString() is { } digest && digest.StartsWith("sha256:", StringComparison.Ordinal)) sha = digest[7..].ToLowerInvariant();
                break;
            }
        }
        return new Release(ParseVersion(tag), tag, url, sha);
    }

    /// <summary>"v0.6.0" → 0.6.0.0 (missing parts count as 0, suffixes like "-beta" are ignored).</summary>
    public static Version ParseVersion(string tag)
    {
        var core = tag.TrimStart('v', 'V').Split('-', '+')[0];
        var parts = core.Split('.').Select(p => int.TryParse(p, out var n) ? n : 0).Concat([0, 0, 0, 0]).Take(4).ToArray();
        return new Version(parts[0], parts[1], parts[2], parts[3]);
    }
}
