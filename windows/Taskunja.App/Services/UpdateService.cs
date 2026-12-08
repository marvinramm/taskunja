using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace Taskunja.App.Services;

/// <summary>
/// Looks for a newer release on GitHub once after the start and offers it in a single notification.
/// Clicking it downloads the setup for this architecture, installs it silently and restarts Taskunja.
/// </summary>
public sealed class UpdateService(AppServices app)
{
    private const string LatestReleaseUrl = "https://api.github.com/repos/marvinramm/taskunja/releases/latest";
    private const string ReleasesPage = "https://github.com/marvinramm/taskunja/releases/latest";

    private static readonly HttpClient Http = CreateClient();
    private int _checked;
    private int _installing;
    private Release? _latest;

    private sealed record Release(Version Version, string Tag, string? SetupUrl);

    private static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Taskunja-Windows");
        return http;
    }

    public static Version Current => typeof(UpdateService).Assembly.GetName().Version ?? new Version(0, 0);

    /// <summary>Installed with the setup (not portable / not a dev build): the update can be installed in place.</summary>
    private static bool CanInstall =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe")) && !File.Exists(Path.Combine(AppContext.BaseDirectory, "portable"));

    /// <summary>Newer version found by the last check ("0.7.0"), or null.</summary>
    public string? AvailableVersion => _latest is { } r && r.Version > Current ? r.Version.ToString(3) : null;

    /// <summary>
    /// Checks once per start, shortly after launch, if enabled in the settings. Every version is announced
    /// only once, so an ignored notification does not come back on the next start.
    /// </summary>
    public void CheckOnce()
    {
        if (Program.Demo || !app.Settings.Current.CheckUpdates || Interlocked.Exchange(ref _checked, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(8)).ConfigureAwait(false);
                var version = await CheckNowAsync().ConfigureAwait(false);
                if (version is null || app.Settings.Current.NotifiedUpdate == version) return;
                app.Settings.Update(s => s.NotifiedUpdate = version);
                app.Reminders.ShowNotification(new AppNotificationBuilder()
                    .AddArgument("action", "update")
                    .AddText(L.S("update_available_title"))
                    .AddText(L.F("update_available_text", version))
                    .AddButton(new AppNotificationButton(L.S("update_install")).AddArgument("action", "update")));
            }
            catch (Exception) { /* offline or GitHub unreachable: try again on the next start */ }
        });
    }

    /// <summary>Asks GitHub for the newest release; returns its version when it is newer than this app.</summary>
    public async Task<string?> CheckNowAsync()
    {
        _latest = await FetchLatestAsync().ConfigureAwait(false);
        return AvailableVersion;
    }

    /// <summary>Downloads and runs the new setup, then closes Taskunja (the setup restarts it).</summary>
    public async Task InstallAsync()
    {
        if (Interlocked.Exchange(ref _installing, 1) == 1) return;
        try
        {
            var release = _latest ?? await FetchLatestAsync().ConfigureAwait(false);
            if (!CanInstall || release.SetupUrl is null)
            {
                Process.Start(new ProcessStartInfo(ReleasesPage) { UseShellExecute = true });
                return;
            }
            app.Reminders.ShowInfo(L.F("update_downloading", release.Version.ToString(3)));

            var dir = Path.Combine(Path.GetTempPath(), "Taskunja-update");
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            Directory.CreateDirectory(dir);
            var setup = Path.Combine(dir, $"Taskunja-Setup-{release.Tag}.exe");
            using (var resp = await Http.GetAsync(release.SetupUrl, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                await using var file = File.Create(setup);
                await resp.Content.CopyToAsync(file).ConfigureAwait(false);
            }

            // Silent update into the existing installation; /RELAUNCH=1 lets the setup start Taskunja again.
            Process.Start(new ProcessStartInfo(setup, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /RELAUNCH=1") { UseShellExecute = true });
            App.Current?.Dispatcher.TryEnqueue(() => App.Current!.Quit());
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

    private static async Task<Release> FetchLatestAsync()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUrl);
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await Http.SendAsync(req).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        var version = ParseVersion(tag);

        var arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        string? url = null;
        if (root.TryGetProperty("assets", out var assets))
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString() ?? "";
                if (!name.StartsWith($"Taskunja-Setup-{arch}-", StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                var link = asset.GetProperty("browser_download_url").GetString();
                if (link is not null && link.StartsWith("https://github.com/", StringComparison.Ordinal)) url = link;
                break;
            }
        }
        return new Release(version, tag, url);
    }

    /// <summary>"v0.6.0" → 0.6.0.0 (missing parts count as 0, suffixes like "-beta" are ignored).</summary>
    public static Version ParseVersion(string tag)
    {
        var core = tag.TrimStart('v', 'V').Split('-', '+')[0];
        var parts = core.Split('.').Select(p => int.TryParse(p, out var n) ? n : 0).Concat([0, 0, 0, 0]).Take(4).ToArray();
        return new Version(parts[0], parts[1], parts[2], parts[3]);
    }
}
