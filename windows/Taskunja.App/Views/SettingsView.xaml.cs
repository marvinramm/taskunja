using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Taskunja.App.Services;
using Taskunja.Core.Api;

namespace Taskunja.App.Views;

public sealed partial class SettingsView : UserControl
{
    private readonly AppServices _app = AppServices.Instance;
    private bool _loading;
    private static readonly string[] Themes = ["system", "light", "dark"];
    private static readonly string[] Backdrops = ["mica", "acrylic", "none"];
    private static readonly int[] Hours = [6, 7, 8, 9, 10, 12, 14, 16, 18, 20];
    private static readonly int[] Intervals = [5, 15, 30, 60, 120];

    public event Action? LoggedOut;

    public SettingsView()
    {
        InitializeComponent();
        foreach (var t in Themes) ThemeBox.Items.Add(L.S("theme_" + t));
        foreach (var b in Backdrops) BackdropBox.Items.Add(L.S("win_backdrop_" + b));
        LanguageBox.Items.Add(L.S("language_system"));
        foreach (var tag in L.Supported) LanguageBox.Items.Add(L.NativeName(tag));
        foreach (var h in Hours) DefaultHourBox.Items.Add(new TimeOnly(h, 0).ToString("t"));
        foreach (var m in Intervals) IntervalBox.Items.Add(L.F("every_n_minutes", m));
        foreach (var t in SoundService.Tones) ToneBox.Items.Add(L.S("tone_" + t));
        ThemeLabel.Text = L.S("win_theme");
        _app.SyncFinished += _ => DispatcherQueue.TryEnqueue(UpdateSyncStatus);
    }

    public void Refresh()
    {
        _loading = true;
        try
        {
            var s = _app.Settings.Current;
            var session = _app.Settings.Session;
            AccountName.Text = session?.DisplayName ?? "";
            AccountServer.Text = session is null ? "" : VikunjaClient.FrontendUrl(session.ApiUrl);
            AccountAuth.Text = L.S(session?.TokenId > 0 ? "auth_api_token_auto" : "auth_token");
            ThemeBox.SelectedIndex = Math.Max(0, Array.IndexOf(Themes, s.Theme));
            BackdropBox.SelectedIndex = Math.Max(0, Array.IndexOf(Backdrops, s.Backdrop));
            LanguageBox.SelectedIndex = string.IsNullOrEmpty(s.Language) ? 0 : Array.IndexOf(L.Supported, s.Language) + 1;

            DefaultProjectBox.Items.Clear();
            var projects = _app.Repo.Projects().Where(p => p.Id > 0).OrderBy(p => p.Position).ToList();
            foreach (var p in projects) DefaultProjectBox.Items.Add(new ComboBoxItem { Content = p.Title, Tag = p.Id });
            DefaultProjectBox.SelectedIndex = projects.FindIndex(p => p.Id == s.DefaultProjectId);
            DefaultHourBox.SelectedIndex = Math.Max(0, Array.IndexOf(Hours, s.DefaultHour));
            IntervalBox.SelectedIndex = Math.Max(0, Array.IndexOf(Intervals, s.SyncIntervalMinutes));

            NotificationsToggle.IsOn = s.Notifications;
            DueToggle.IsOn = s.DueNotifications;
            AutostartToggle.IsOn = s.StartWithWindows;
            TrayToggle.IsOn = s.CloseToTray;
            HotkeyToggle.IsOn = s.GlobalHotkey;
            UpdateToggle.IsOn = s.CheckUpdates;
            DoneSoundToggle.IsOn = s.DoneSound;
            ToneBox.SelectedIndex = Math.Max(0, Array.IndexOf(SoundService.Tones, s.DoneTone));
            ToneBox.IsEnabled = s.DoneSound;
            ShowUpdateState(_app.Updates.AvailableVersion);
            var v = typeof(SettingsView).Assembly.GetName().Version;
            VersionText.Text = L.F("version_by", v is null ? "?" : $"{v.Major}.{v.Minor}.{v.Build}");
            UpdateSyncStatus();
        }
        finally { _loading = false; }
    }

    private void UpdateSyncStatus()
    {
        var s = _app.Settings.Current;
        var pending = _app.Repo.PendingCount();
        SyncStatus.Text = (s.LastSync > 0 ? L.F("last_sync", L.Friendly(DateTimeOffset.FromUnixTimeMilliseconds(s.LastSync))) : L.S("never_synced"))
            + (pending > 0 ? " · " + L.F("pending_changes", pending) : "");
        SyncError.Text = s.LastSyncError ?? "";
        SyncError.Visibility = string.IsNullOrEmpty(s.LastSyncError) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Theme_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ThemeBox.SelectedIndex < 0) return;
        _app.Settings.Update(s => s.Theme = Themes[ThemeBox.SelectedIndex]);
        App.Current!.Window!.ApplyAppearance();
    }

    private void Backdrop_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || BackdropBox.SelectedIndex < 0) return;
        _app.Settings.Update(s => s.Backdrop = Backdrops[BackdropBox.SelectedIndex]);
        App.Current!.Window!.ApplyAppearance();
    }

    private void Language_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LanguageBox.SelectedIndex < 0) return;
        var lang = LanguageBox.SelectedIndex == 0 ? "" : L.Supported[LanguageBox.SelectedIndex - 1];
        _app.Settings.Update(s => s.Language = lang);
        LanguageHint.Visibility = Visibility.Visible;
    }

    private void DefaultProject_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || DefaultProjectBox.SelectedItem is not ComboBoxItem { Tag: long id }) return;
        _app.Settings.Update(s => s.DefaultProjectId = id);
    }

    private void DefaultHour_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || DefaultHourBox.SelectedIndex < 0) return;
        _app.Settings.Update(s => s.DefaultHour = Hours[DefaultHourBox.SelectedIndex]);
    }

    private void Tone_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ToneBox.SelectedIndex < 0) return;
        var tone = SoundService.Tones[ToneBox.SelectedIndex];
        _app.Settings.Update(s => s.DoneTone = tone);
        _app.Sounds.Play(tone); // preview
    }

    private void Interval_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || IntervalBox.SelectedIndex < 0) return;
        _app.Settings.Update(s => s.SyncIntervalMinutes = Intervals[IntervalBox.SelectedIndex]);
        _app.SchedulePeriodic();
    }

    private void Toggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _app.Settings.Update(s =>
        {
            s.Notifications = NotificationsToggle.IsOn;
            s.DueNotifications = DueToggle.IsOn;
            s.CloseToTray = TrayToggle.IsOn;
            s.GlobalHotkey = HotkeyToggle.IsOn;
            s.StartWithWindows = AutostartToggle.IsOn;
            s.CheckUpdates = UpdateToggle.IsOn;
            s.DoneSound = DoneSoundToggle.IsOn;
        });
        ToneBox.IsEnabled = DoneSoundToggle.IsOn;
        if (ReferenceEquals(sender, AutostartToggle))
        {
            try { Autostart.Set(AutostartToggle.IsOn); } catch (Exception) { }
        }
        _app.Repo.NotifyChanged(); // reminders reschedule
    }

    private void ShowUpdateState(string? available)
    {
        UpdateStatus.Text = available is null
            ? L.F("update_installed_version", UpdateService.Current.ToString(3))
            : L.F("update_available_text", available);
        UpdateButton.Content = available is null ? L.S("update_check") : L.S("update_install");
    }

    private async void UpdateCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_app.Updates.AvailableVersion is not null)
        {
            await _app.Updates.InstallAsync();
            return;
        }
        UpdateButton.IsEnabled = false;
        UpdateStatus.Text = L.S("update_checking");
        try
        {
            var available = await _app.Updates.CheckNowAsync();
            ShowUpdateState(available);
            if (available is null) UpdateStatus.Text = L.S("update_up_to_date");
        }
        catch (Exception ex) { UpdateStatus.Text = L.F("update_failed", AppServices.ErrorText(ex)); }
        finally { UpdateButton.IsEnabled = true; }
    }
    private async void SyncNow_Click(object sender, RoutedEventArgs e)
    {
        SyncStatus.Text = L.S("syncing");
        await _app.SyncNowAsync();
        UpdateSyncStatus();
    }

    private async void Logout_Click(object sender, RoutedEventArgs e)
    {
        var pending = _app.Repo.PendingCount();
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = L.S("logout"),
            Content = pending > 0 ? L.F("logout_confirm_pending", pending) : L.S("logout_confirm"),
            PrimaryButtonText = L.S("logout"),
            CloseButtonText = L.S("cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        await _app.LogoutAsync();
        LoggedOut?.Invoke();
    }
}
