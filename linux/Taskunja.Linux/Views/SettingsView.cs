using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Taskunja.App.Controls;
using Taskunja.App.Services;
using Taskunja.Core.Api;
using Taskunja.Core.Data;

namespace Taskunja.App.Views;

public sealed class SettingsView : UserControl
{
    private static readonly string[] Themes = ["system", "light", "dark"];
    private static readonly int[] Hours = [6, 7, 8, 9, 10, 12, 14, 16, 18, 20];
    private static readonly int[] Intervals = [5, 15, 30, 60, 120];

    private readonly AppServices _app = AppServices.Instance;
    private readonly MainWindow _window;
    private readonly TextBlock _syncStatus = Ui.Wrapped(""), _syncError = Ui.Wrapped("", "caption", "error"), _updateStatus = Ui.Wrapped("", "caption");
    private readonly Button _update;

    public SettingsView(MainWindow window)
    {
        _window = window;
        var s = _app.Settings.Current;
        var session = _app.Settings.Session;
        var panel = Ui.Col(4, Ui.Text(L.S("settings"), "h1"));
        panel.MaxWidth = 880;
        panel.Margin = new Thickness(32, 16, 32, 40);

        void Section(string key)
        {
            var t = Ui.Text(L.S(key), "strong");
            t.Margin = new Thickness(2, 18, 0, 6);
            panel.Children.Add(t);
        }
        void Row(string icon, Control text, params Control[] controls)
        {
            var right = Ui.Row(12, controls);
            right.VerticalAlignment = VerticalAlignment.Center;
            text.VerticalAlignment = VerticalAlignment.Center;
            panel.Children.Add(new Border { MinHeight = 64, Child = Ui.Columns("Auto,*,Auto", 16, new Icon(icon, 20), text, right) }.Cls("card"));
        }
        StackPanel Texts(string title, string? description = null)
        {
            var c = Ui.Col(1, Ui.Wrapped(title));
            if (description is not null) c.Children.Add(Ui.Wrapped(description, "caption"));
            return c;
        }

        Section("account");
        Row("person", Ui.Col(1, Ui.Wrapped(session?.DisplayName is { Length: > 0 } name ? name : session?.Username ?? ""),
                Ui.Wrapped(session is null ? "" : VikunjaClient.FrontendUrl(session.ApiUrl), "caption"),
                Ui.Wrapped(L.S(session?.TokenId > 0 ? "auth_api_token_auto" : "auth_token"), "caption")),
            Ui.Button(L.S("logout"), () => LogoutAsync().Fire()));

        Section("appearance");
        Row("color", Texts(L.S("win_theme")), Choice(L.S("win_theme"), Themes.Select(t => L.S("theme_" + t)), Array.IndexOf(Themes, s.Theme), i =>
        {
            _app.Settings.Update(x => x.Theme = Themes[i]);
            App.Current!.ApplyTheme();
        }));
        var restart = Ui.Wrapped(L.S("win_restart_language"), "caption");
        restart.IsVisible = false;
        Row("local_language", Ui.Col(1, Ui.Text(L.S("language")), restart),
            Choice(L.S("language"), L.Supported.Select(L.NativeName).Prepend(L.S("language_system")), Array.IndexOf(L.Supported, s.Language) + 1, i =>
            {
                _app.Settings.Update(x => x.Language = i == 0 ? "" : L.Supported[i - 1]);
                restart.IsVisible = true;
            }));

        Section("tasks");
        var projects = _app.Repo.Projects().Where(p => p.Id > 0).OrderBy(p => p.Position).ToList();
        Row("folder", Texts(L.S("default_project")), Choice(L.S("default_project"), projects.Select(p => p.Title), projects.FindIndex(p => p.Id == s.DefaultProjectId),
            i => _app.Settings.Update(x => x.DefaultProjectId = projects[i].Id)));
        Row("clock", Texts(L.S("default_time")), Choice(L.S("default_time"), Hours.Select(h => new TimeOnly(h, 0).ToString("t")), Math.Max(0, Array.IndexOf(Hours, s.DefaultHour)),
            i => _app.Settings.Update(x => x.DefaultHour = Hours[i])));

        Section("notifications");
        Row("alert", Texts(L.S("reminder_notifications")), Switch(L.S("reminder_notifications"), s.Notifications, (x, on) => x.Notifications = on));
        Row("calendar_clock", Texts(L.S("due_notifications"), L.S("due_notifications_desc")), Switch(L.S("due_notifications"), s.DueNotifications, (x, on) => x.DueNotifications = on));

        Section("sounds");
        var tone = Choice(L.S("done_tone"), SoundService.Tones.Select(t => L.S("tone_" + t)), Math.Max(0, Array.IndexOf(SoundService.Tones, s.DoneTone)), i =>
        {
            _app.Settings.Update(x => x.DoneTone = SoundService.Tones[i]);
            _app.Sounds.Play(SoundService.Tones[i]); // preview
        });
        tone.IsEnabled = s.DoneSound;
        Row("speaker_2", Texts(L.S("done_sound"), L.S("done_sound_desc")), tone, Switch(L.S("done_sound"), s.DoneSound, (x, on) => x.DoneSound = on, on => tone.IsEnabled = on));

        var linux = Ui.Text("Linux", "strong");
        linux.Margin = new Thickness(2, 18, 0, 6);
        panel.Children.Add(linux);
        Row("power", Texts(L.S("win_autostart"), L.S("win_autostart_desc")), Switch(L.S("win_autostart"), Autostart.IsEnabled, (x, on) => x.StartWithWindows = on, on =>
        {
            try { Autostart.Set(on); } catch (Exception e) { LinuxPaths.LogError(e); }
        }));
        Row("window_multiple", Texts(L.S("win_close_to_tray"), L.S("win_close_to_tray_desc")), Switch(L.S("win_close_to_tray"), s.CloseToTray, (x, on) => x.CloseToTray = on));
        var hotkeyText = Texts(L.S("win_hotkey"), L.S("win_hotkey_desc"));
        void ShowHotkeyState() => ((TextBlock)hotkeyText.Children[1]).Text = App.Current?.HotkeyState == HotkeyState.Unavailable
            ? L.F("lnx_hotkey_command", LinuxPaths.Executable + " --quick-add")
            : L.S("win_hotkey_desc");
        ShowHotkeyState();
        Row("keyboard", hotkeyText, Switch(L.S("win_hotkey"), s.GlobalHotkey, (x, on) => x.GlobalHotkey = on, _ => Ui.After(TimeSpan.FromSeconds(1), ShowHotkeyState)));

        Section("sync");
        Row("arrow_sync", Texts(L.S("sync_interval")), Choice(L.S("sync_interval"), Intervals.Select(m => L.F("every_n_minutes", m)), Math.Max(0, Array.IndexOf(Intervals, s.SyncIntervalMinutes)), i =>
        {
            _app.Settings.Update(x => x.SyncIntervalMinutes = Intervals[i]);
            _app.SchedulePeriodic();
        }));
        Row("cloud_arrow_up", Ui.Col(1, _syncStatus, _syncError), Ui.Button(L.S("sync_now"), () => SyncAsync().Fire()));

        Section("updates");
        _update = Ui.Button("", () => UpdateAsync().Fire());
        Row("arrow_download", Ui.Col(1, Ui.Wrapped(L.S("update_auto")), Ui.Wrapped(L.S("update_auto_desc"), "caption"), _updateStatus), _update,
            Switch(L.S("update_auto"), s.CheckUpdates, (x, on) => x.CheckUpdates = on));

        Section("about");
        var about = Ui.Col(4, Ui.Text("Taskunja for Linux", "strong"), Ui.Wrapped(L.F("version_by", UpdateService.Current.ToString(3)), "caption"));
        foreach (var key in new[] { "win_about_desc", "license_desc", "not_affiliated" }) about.Children.Add(Ui.Wrapped(L.S(key), "caption"));
        about.Children.Add(Ui.Row(12,
            Ui.Button(L.S("source_code"), () => LinuxPaths.Open("https://github.com/marvinramm/taskunja"), "link"),
            Ui.Button(L.S("license"), () => LinuxPaths.Open("https://github.com/marvinramm/taskunja/blob/main/LICENSE"), "link"),
            Ui.Button(L.S("open_source_licenses"), () => LinuxPaths.Open(System.IO.Path.Combine(AppContext.BaseDirectory, "THIRD-PARTY-NOTICES.txt")), "link")));
        panel.Children.Add(new Border { Child = Ui.Columns("Auto,*", 16, new Image { Source = MainWindow.LoadLogo(), Width = 36, Height = 36, VerticalAlignment = VerticalAlignment.Top }, about) }.Cls("card"));
        Row("keyboard", Ui.Col(2, Ui.Text(L.S("win_shortcuts")), Ui.Wrapped(L.S("win_shortcuts_text"), "caption"), Ui.Wrapped(L.S("quick_add_help"), "caption")));

        Content = new ScrollViewer { Content = panel };
        ShowSyncStatus();
        ShowUpdateState();
        AttachedToVisualTree += (_, _) => _app.SyncFinished += OnSyncFinished;
        DetachedFromVisualTree += (_, _) => _app.SyncFinished -= OnSyncFinished;
    }

    private static ComboBox Choice(string name, IEnumerable<string> items, int selected, Action<int> changed)
    {
        var box = new ComboBox { MinWidth = 180, ItemsSource = items.ToList(), SelectedIndex = selected };
        AutomationProperties.SetName(box, name);
        box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0) changed(box.SelectedIndex); };
        return box;
    }

    private ToggleSwitch Switch(string name, bool value, Action<AppSettings, bool> set, Action<bool>? then = null)
    {
        var toggle = new ToggleSwitch { IsChecked = value };
        AutomationProperties.SetName(toggle, name);
        toggle.IsCheckedChanged += (_, _) =>
        {
            var on = toggle.IsChecked == true;
            _app.Settings.Update(s => set(s, on));
            then?.Invoke(on);
            _app.Repo.NotifyChanged(); // reminders reschedule
        };
        return toggle;
    }

    private void OnSyncFinished(Exception? error) => Dispatcher.UIThread.Post(ShowSyncStatus);

    private void ShowSyncStatus()
    {
        var s = _app.Settings.Current;
        var pending = _app.Repo.PendingCount();
        _syncStatus.Text = (s.LastSync > 0 ? L.F("last_sync", L.Friendly(DateTimeOffset.FromUnixTimeMilliseconds(s.LastSync))) : L.S("never_synced"))
            + (pending > 0 ? " · " + L.F("pending_changes", pending) : "");
        _syncError.Text = s.LastSyncError ?? "";
        _syncError.IsVisible = !string.IsNullOrEmpty(s.LastSyncError);
    }

    private async Task SyncAsync()
    {
        _syncStatus.Text = L.S("syncing");
        await _app.SyncNowAsync();
        ShowSyncStatus();
    }

    private void ShowUpdateState()
    {
        var available = _app.Updates.AvailableVersion;
        _updateStatus.Text = available is null ? L.F("update_installed_version", UpdateService.Current.ToString(3)) : UpdateService.AvailableText(available);
        _update.Content = available is null ? L.S("update_check") : UpdateService.InstallText;
    }

    private async Task UpdateAsync()
    {
        if (_app.Updates.AvailableVersion is not null)
        {
            await _app.Updates.InstallAsync();
            return;
        }
        _update.IsEnabled = false;
        _updateStatus.Text = L.S("update_checking");
        try
        {
            var available = await _app.Updates.CheckNowAsync();
            ShowUpdateState();
            if (available is null) _updateStatus.Text = L.S("update_up_to_date");
        }
        catch (Exception ex) { _updateStatus.Text = L.F("update_failed", AppServices.ErrorText(ex)); }
        finally { _update.IsEnabled = true; }
    }

    private async Task LogoutAsync()
    {
        var pending = _app.Repo.PendingCount();
        if (!await _window.Dialogs.ConfirmAsync(L.S("logout"), pending > 0 ? L.F("logout_confirm_pending", pending) : L.S("logout_confirm"), L.S("logout"))) return;
        await _app.LogoutAsync();
        _window.ShowContent();
    }
}
