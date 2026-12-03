using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Taskunja.Core.Logic;

namespace Taskunja.App.Services;

/// <summary>
/// Looks for a new release on GitHub once, shortly after start, and announces every version with a single
/// notification. Clicking it downloads the matching setup and runs it silently; the setup starts the new version.
/// </summary>
public sealed class UpdateService(AppServices app)
{
    private static readonly HttpClient Http = CreateClient();
    private bool _checkedAfterStart;

    /// <summary>Newest release found by the last check (null = none or not checked yet).</summary>
    public AppRelease? Available { get; private set; }

    public static string CurrentVersion
    {
        get
        {
            var v = typeof(UpdateService).Assembly.GetName().Version;
            return v is null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    /// <summary>Only installs made by the setup can update themselves (not portable copies or dev builds).</summary>
    public static bool CanSelfUpdate =>
        !Program.Demo
        && File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"))
        && !File.Exists(Path.Combine(AppContext.BaseDirectory, "portable"));

    private static string Arch => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";

    private static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Taskunja-Windows/" + CurrentVersion);
        return http;
    }

    /// <summary>Asks GitHub for the latest release; returns it when it is newer than this app.</summary>
    public async Task<AppRelease?> CheckAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Updates.LatestReleaseUrl);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var release = Updates.ParseWindowsRelease(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false), Arch);
        Available = release is not null && Updates.IsNewer(release.Version, CurrentVersion) ? release : null;
        return Available;
    }

    /// <summary>Called once after start: waits a little (start-up stays fast), then notifies about a new version once.</summary>
    public void CheckAfterStart()
    {
        if (_checkedAfterStart || !CanSelfUpdate || !app.Settings.Current.CheckUpdates) return;
        _checkedAfterStart = true;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(20)).ConfigureAwait(false);
                if (await CheckAsync().ConfigureAwait(false) is not { } release) return;
                if (app.Settings.Current.NotifiedUpdate == release.Version) return;
                var notification = new AppNotificationBuilder()
                    .AddArgument("action", "update")
                    .AddText(L.S("update_available"))
                    .AddText(L.F("win_update_text", release.Version))
                    .BuildNotification();
                AppNotificationManager.Default.Show(notification);
                app.Settings.Update(s => s.NotifiedUpdate = release.Version);
            }
            catch (Exception) { /* offline or GitHub unreachable: try again next start */ }
        });
    }

    /// <summary>Downloads the setup into the temp folder. <paramref name="progress"/> gets 0..1, or -1 when the size is unknown.</summary>
    public async Task<string> DownloadAsync(AppRelease release, IProgress<double>? progress, CancellationToken ct)
    {
        var dir = Path.Combine(Path.GetTempPath(), "Taskunja-Update");
        if (Directory.Exists(dir))
        {
            foreach (var old in Directory.GetFiles(dir)) { try { File.Delete(old); } catch (IOException) { } }
        }
        Directory.CreateDirectory(dir);
        var target = Path.Combine(dir, $"Taskunja-Setup-{Arch}-v{release.Version}.exe");

        using var response = await Http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength ?? release.Size;
        await using (var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        await using (var output = File.Create(target))
        {
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                done += read;
                progress?.Report(total > 0 ? (double)done / total : -1);
            }
        }
        if (total > 0 && new FileInfo(target).Length != total) throw new IOException("Incomplete download");
        return target;
    }

    /// <summary>Starts the setup silently (it closes this app, installs into the same folder and starts the new version).</summary>
    public static void StartInstaller(string setup) =>
        Process.Start(new ProcessStartInfo(setup, "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /update=1")
        {
            UseShellExecute = true, // shows the UAC prompt when Taskunja was installed for all users
        });
}
