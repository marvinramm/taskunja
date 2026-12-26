using System.Net.NetworkInformation;
#if WINDOWS
using System.Security.Cryptography;
using System.Text;
#endif
using Taskunja.Core;
using Taskunja.Core.Api;
using Taskunja.Core.Data;

namespace Taskunja.App.Services;

#if WINDOWS
/// <summary>Encrypts the session token for the current Windows user (DPAPI).</summary>
internal sealed class DpapiProtector : ISecretProtector
{
    private static readonly byte[] Entropy = "Taskunja.Session.v1"u8.ToArray();

    public string Protect(string plain) =>
        Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.CurrentUser));

    public string? Unprotect(string protectedValue)
    {
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(protectedValue), Entropy, DataProtectionScope.CurrentUser)); }
        catch (Exception) { return null; }
    }
}

#endif

/// <summary>
/// Application wide services (manual composition – no DI container needed).
/// This file is compiled into the Windows and the Linux app.
/// </summary>
public sealed class AppServices : IDisposable
{
    public static AppServices Instance { get; private set; } = null!;

    public string DataDir { get; }
    public SettingsStore Settings { get; }
    public Store Store { get; }
    public TaskRepository Repo { get; }
    public SyncEngine Sync { get; }
    public AuthService Auth { get; }
    public ReminderService Reminders { get; }
    public UpdateService Updates { get; }
    public SoundService Sounds { get; }

    /// <summary>Raised after every sync with the error (null = success).</summary>
    public event Action<Exception?>? SyncFinished;

    private VikunjaClient? _client;
    private string? _clientKey;
    private readonly Timer _debounce;
    private readonly Timer _periodic;

    public AppServices()
    {
        Instance = this;
#if WINDOWS
        // Portable mode: a "portable" file next to the exe keeps all data in .\data
        var exeDir = AppContext.BaseDirectory;
        DataDir = File.Exists(Path.Combine(exeDir, "portable"))
            ? Path.Combine(exeDir, "data")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Taskunja");
#else
        DataDir = LinuxPaths.DataDir;
#endif
        if (Program.Demo)
        {
            // Fresh sample data on every demo start
            DataDir = Path.Combine(DataDir, "demo");
            if (Directory.Exists(DataDir)) Directory.Delete(DataDir, recursive: true);
        }
        Directory.CreateDirectory(DataDir);

#if WINDOWS
        ISecretProtector protector = new DpapiProtector();
#else
        ISecretProtector protector = LinuxPaths.CreateProtector(DataDir);
#endif
        Settings = new SettingsStore(Path.Combine(DataDir, "settings.json"), protector);
        Settings.Load();
        Store = new Store(Path.Combine(DataDir, "taskunja.db"));
        if (Program.Demo)
        {
            DemoData.Seed(Store, Settings);
            Settings.Update(s =>
            {
                if (Program.Options.TryGetValue("theme", out var theme)) s.Theme = theme;
                if (Program.Options.TryGetValue("backdrop", out var backdrop)) s.Backdrop = backdrop;
                if (Program.Options.TryGetValue("lang", out var lang)) s.Language = lang;
            });
        }
        Repo = new TaskRepository(Store)
        {
            DefaultHour = () => Settings.Current.DefaultHour,
            DefaultProjectId = () => Settings.Current.DefaultProjectId,
        };
        Sync = new SyncEngine(Repo, Client);
        Auth = new AuthService(Settings);
        Reminders = new ReminderService(this);
        Updates = new UpdateService(this);
        Sounds = new SoundService(this);

        _debounce = new Timer(_ => _ = SyncNowAsync(), null, Timeout.Infinite, Timeout.Infinite);
        _periodic = new Timer(_ => _ = SyncNowAsync(), null, Timeout.Infinite, Timeout.Infinite);
        Repo.LocalChanged += () => _debounce.Change(1500, Timeout.Infinite);
        NetworkChange.NetworkAvailabilityChanged += (_, e) => { if (e.IsAvailable) _debounce.Change(3000, Timeout.Infinite); };
    }

    public bool IsSignedIn => Settings.Session is not null;

    public VikunjaClient? Client()
    {
        var s = Settings.Session;
        if (s is null || Program.Demo) return null;
        var key = s.ApiUrl + "|" + s.Token;
        if (_client is null || _clientKey != key)
        {
            _client = new VikunjaClient(s.ApiUrl, () => Settings.Session?.Token);
            _clientKey = key;
        }
        return _client;
    }

    /// <summary>Loads cached data (fast, before the window shows content) and starts background work.</summary>
    public void Start()
    {
        Repo.Load();
        Reminders.Start();
        SchedulePeriodic();
        Updates.StartChecking();
    }

    public void SchedulePeriodic()
    {
        var minutes = Math.Max(5, Settings.Current.SyncIntervalMinutes);
        _periodic.Change(IsSignedIn ? TimeSpan.FromSeconds(2) : Timeout.InfiniteTimeSpan, TimeSpan.FromMinutes(minutes));
    }

    public async Task<Exception?> SyncNowAsync()
    {
        if (!IsSignedIn || Program.Demo) return null;
        var error = await Sync.SyncAsync().ConfigureAwait(false);
        var synced = error is null or RejectedException;
        var known = Settings.Current.LastSyncError;
        if (synced && Sync.ServerDefaultProjectId > 0 && Settings.Current.DefaultProjectId == 0)
            Settings.Update(s => s.DefaultProjectId = Sync.ServerDefaultProjectId);
        Settings.Update(s =>
        {
            if (synced) s.LastSync = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            s.LastSyncError = error is null ? null : ErrorText(error);
        });
        // A refused change is tried again with every sync: announce it once, the settings keep showing it.
        SyncFinished?.Invoke(error is RejectedException && Settings.Current.LastSyncError == known ? null : error);
        return error;
    }

    public static string ErrorText(Exception e) => e switch
    {
        OfflineException => L.S("win_offline"),
        ApiException { Status: System.Net.HttpStatusCode.Unauthorized } => L.S("win_session_expired"),
        ApiException a => a.Message,
        RejectedException { Count: 1 } r => L.F("sync_rejected", r.TaskTitle, r.Message),
        RejectedException r => L.F("sync_rejected_more", r.TaskTitle, r.Count - 1, r.Message),
        _ => e.Message,
    };

    public async Task LogoutAsync()
    {
        await Auth.LogoutAsync().ConfigureAwait(false);
        Repo.ClearAll();
        SchedulePeriodic();
    }

    public void Dispose()
    {
        _debounce.Dispose();
        _periodic.Dispose();
        Reminders.Dispose();
        Store.Dispose();
    }
}
