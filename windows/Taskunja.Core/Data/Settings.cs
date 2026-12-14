using System.Text.Json;
using System.Text.Json.Serialization;

namespace Taskunja.Core.Data;

public sealed class AppSettings
{
    public string Theme { get; set; } = "system";          // system | light | dark
    public string Language { get; set; } = "";             // "" = system language
    public string Backdrop { get; set; } = "mica";          // mica | acrylic | none
    public long DefaultProjectId { get; set; }
    public int DefaultHour { get; set; } = 12;
    public bool Notifications { get; set; } = true;
    public bool DueNotifications { get; set; } = true;
    public int SyncIntervalMinutes { get; set; } = 15;
    public bool CloseToTray { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool GlobalHotkey { get; set; } = true;
    /// <summary>Look for a new release on GitHub after the start (one notification per version).</summary>
    public bool CheckUpdates { get; set; } = true;
    /// <summary>Last version announced in a notification, so every release is offered only once.</summary>
    public string? NotifiedUpdate { get; set; }
    /// <summary>Sound when a task is ticked off, and which one (see SoundService.Tones).</summary>
    public bool DoneSound { get; set; } = true;
    public string DoneTone { get; set; } = "chime";
    public long LastSync { get; set; }
    public string? LastSyncError { get; set; }
    /// <summary>Last view per project: "list" | "kanban" | "calendar" (key = project id).</summary>
    public Dictionary<string, string> ProjectViews { get; set; } = [];

    // Window placement
    public int WindowX { get; set; } = int.MinValue;
    public int WindowY { get; set; } = int.MinValue;
    public int WindowWidth { get; set; } = 1180;
    public int WindowHeight { get; set; } = 760;
    public bool WindowMaximized { get; set; }

    /// <summary>Session JSON, encrypted for the current Windows user (DPAPI).</summary>
    public string? ProtectedSession { get; set; }
}

public interface ISecretProtector
{
    string Protect(string plain);
    string? Unprotect(string protectedValue);
}

/// <summary>Stores settings as JSON in %LOCALAPPDATA%\Taskunja (atomic writes).</summary>
public sealed class SettingsStore(string path, ISecretProtector protector)
{
    private readonly Lock _lock = new();
    public AppSettings Current { get; private set; } = new();
    public Session? Session { get; private set; }
    public event Action? Changed;

    public void Load()
    {
        lock (_lock)
        {
            try
            {
                if (File.Exists(path))
                    Current = JsonSerializer.Deserialize(File.ReadAllText(path), SettingsJson.Default.AppSettings) ?? new AppSettings();
            }
            catch (Exception) { Current = new AppSettings(); }
            Session = null;
            if (Current.ProtectedSession is { } enc && protector.Unprotect(enc) is { } json)
            {
                try { Session = JsonSerializer.Deserialize(json, SettingsJson.Default.Session); } catch (JsonException) { }
            }
        }
    }

    public void Update(Action<AppSettings> change)
    {
        lock (_lock)
        {
            change(Current);
            Write();
        }
        Changed?.Invoke();
    }

    public void SetSession(Session? session)
    {
        lock (_lock)
        {
            Session = session;
            Current.ProtectedSession = session is null ? null : protector.Protect(JsonSerializer.Serialize(session, SettingsJson.Default.Session));
            if (session is null) { Current.LastSync = 0; Current.LastSyncError = null; Current.DefaultProjectId = 0; }
            Write();
        }
        Changed?.Invoke();
    }

    private void Write()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(Current, SettingsJson.Default.AppSettings));
        File.Move(tmp, path, overwrite: true);
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(Session))]
internal sealed partial class SettingsJson : JsonSerializerContext;
