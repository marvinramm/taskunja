using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Taskunja.App.Services;
using Taskunja.App.Views;
using Windows.Graphics;
using WinRT.Interop;

namespace Taskunja.App;

public sealed partial class MainWindow : Window
{
    private const int HotkeyId = 0x7A51;
    private readonly AppServices _app = App.Current!.Services;
    private readonly nint _hwnd;
    private readonly TrayIcon _tray;
    private QuickAddWindow? _quickAdd;
    private ShellView? _shell;
    private bool _exiting;
    private bool _hotkeyRegistered;
    private static bool _toldAboutTray;

    public MainWindow()
    {
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Taskunja.ico"));
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        RootGrid.Loaded += (_, _) =>
        {
            MatchTitleBarHeight();
            RootGrid.XamlRoot.Changed += (_, _) => MatchTitleBarHeight();
        };
        ApplyAppearance();
        RestorePlacement();

        _tray = new TrayIcon(_hwnd);
        _tray.OpenRequested += () => ShowAndFocus();
        _tray.NewTaskRequested += ShowQuickAdd;
        _tray.SyncRequested += () => _ = _app.SyncNowAsync();
        _tray.ExitRequested += () => App.Current!.Quit();
        _tray.Show("Taskunja");
        Native.HookWindow(_hwnd, OnMessage);
        UpdateHotkey();

        AppWindow.Closing += (_, e) =>
        {
            if (_exiting) return;
            SavePlacement();
            if (_app.Settings.Current.CloseToTray && _app.IsSignedIn)
            {
                e.Cancel = true;
                HideToTray();
            }
            else
            {
                e.Cancel = true;
                App.Current!.Quit();
            }
        };

        _app.Settings.Changed += () => DispatcherQueue.TryEnqueue(UpdateHotkey);
        _app.Sync.RunningChanged += running => DispatcherQueue.TryEnqueue(() =>
        {
            SyncRing.IsActive = running;
            SyncRing.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        });
        ShowContent();
    }

    /// <summary>Shows the login or the main UI depending on the session.</summary>
    public void ShowContent()
    {
        if (_app.IsSignedIn)
        {
            _shell = new ShellView();
            Host.Content = _shell;
        }
        else
        {
            _shell = null;
            Host.Content = new LoginView(onSignedIn: () =>
            {
                _app.SchedulePeriodic();
                ShowContent();
            });
        }
    }

    public void ApplyAppearance()
    {
        var s = _app.Settings.Current;
        SystemBackdrop = s.Backdrop switch
        {
            "acrylic" => new DesktopAcrylicBackdrop(),
            "none" => null,
            _ => new MicaBackdrop { Kind = MicaKind.Base },
        };
        var theme = s.Theme switch { "light" => ElementTheme.Light, "dark" => ElementTheme.Dark, _ => ElementTheme.Default };
        RootGrid.RequestedTheme = theme;
        var dark = theme == ElementTheme.Dark || (theme == ElementTheme.Default && Application.Current.RequestedTheme == ApplicationTheme.Dark);
        var themeChanged = ViewModels.Palette.Dark != dark;
        ViewModels.Palette.Dark = dark;
        if (themeChanged && Host.Content is not null) ShowContent(); // rebuild so code-created brushes use the new theme
        // Solid background must follow the chosen theme, not the system theme (Windows 11 base colors).
        RootGrid.Background = s.Backdrop == "none"
            ? new SolidColorBrush(dark ? Windows.UI.Color.FromArgb(255, 0x20, 0x20, 0x20) : Windows.UI.Color.FromArgb(255, 0xF3, 0xF3, 0xF3))
            : null;
        AppWindow.TitleBar.ButtonForegroundColor = dark ? Colors.White : Colors.Black;
        AppWindow.TitleBar.ButtonBackgroundColor = Colors.Transparent;
        AppWindow.TitleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
    }

    /// <summary>
    /// The caption buttons are as tall as the system title bar; the app's own title row must match it exactly,
    /// otherwise their hover background reaches into (or stops short of) the content below.
    /// </summary>
    private void MatchTitleBarHeight()
    {
        var scale = RootGrid.XamlRoot?.RasterizationScale ?? 1;
        var height = AppWindow.TitleBar.Height / scale;
        if (height > 0 && Math.Abs(TitleRow.Height.Value - height) > 0.5) TitleRow.Height = new GridLength(height);
    }

    // ---- update -------------------------------------------------------------------------

    private bool _updating;

    /// <summary>Downloads the newest release with a progress dialog, then runs the setup and exits.</summary>
    public async Task InstallUpdateAsync()
    {
        if (_updating) return;
        _updating = true;
        ShowAndFocus();
        if (RootGrid.XamlRoot is null)
        {
            var loaded = new TaskCompletionSource();
            RootGrid.Loaded += (_, _) => loaded.TrySetResult();
            await loaded.Task;
        }

        var status = new TextBlock { Text = L.S("update_checking"), TextWrapping = TextWrapping.Wrap };
        var bar = new ProgressBar { IsIndeterminate = true, Maximum = 1 };
        var panel = new StackPanel { Spacing = 16, MinWidth = 320 };
        panel.Children.Add(status);
        panel.Children.Add(bar);
        using var cts = new CancellationTokenSource();
        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = L.S("update_available"),
            Content = panel,
            CloseButtonText = L.S("cancel"),
            RequestedTheme = RootGrid.RequestedTheme,
        };
        dialog.CloseButtonClick += (_, _) => cts.Cancel();
        try
        {
            _ = dialog.ShowAsync();
            var release = _app.Updater.Available ?? await _app.Updater.CheckAsync(cts.Token);
            if (release is null)
            {
                status.Text = L.S("update_up_to_date");
                bar.Visibility = Visibility.Collapsed;
                dialog.CloseButtonText = L.S("ok");
                return;
            }
            dialog.Title = $"Taskunja {release.Version}";
            status.Text = L.S("update_downloading");
            var progress = new Progress<double>(p =>
            {
                bar.IsIndeterminate = p < 0;
                if (p >= 0) bar.Value = p;
            });
            var setup = await _app.Updater.DownloadAsync(release, progress, cts.Token);
            status.Text = L.S("win_update_installing");
            bar.IsIndeterminate = true;
            UpdateService.StartInstaller(setup);
            dialog.Hide();
            App.Current!.Quit();
        }
        catch (OperationCanceledException) { dialog.Hide(); }
        catch (System.ComponentModel.Win32Exception) { dialog.Hide(); } // UAC prompt declined
        catch (Exception ex)
        {
            status.Text = L.F("update_failed", ex.Message);
            bar.Visibility = Visibility.Collapsed;
            dialog.CloseButtonText = L.S("ok");
        }
        finally { _updating = false; }
    }

    // ---- show / hide ----------------------------------------------------------------------

    public void ShowAndFocus(long taskId = 0)
    {
        Native.SetEfficiencyMode(false);
        AppWindow.Show();
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } p) p.Restore();
        Activate();
        Native.SetForegroundWindow(_hwnd);
        if (taskId != 0) _shell?.OpenTask(taskId);
    }

    public void HideToTray(bool initial = false)
    {
        AppWindow.Hide();
        if (!initial && !_toldAboutTray)
        {
            _toldAboutTray = true;
            _app.Reminders.ShowInfo(L.S("win_still_running"));
        }
        Native.SetEfficiencyMode(true);
    }

    public void ShowQuickAdd()
    {
        if (!_app.IsSignedIn) { ShowAndFocus(); return; }
        _quickAdd ??= new QuickAddWindow();
        _quickAdd.ShowCentered();
    }

    private void UpdateHotkey()
    {
        var wanted = _app.Settings.Current.GlobalHotkey;
        if (wanted && !_hotkeyRegistered)
            _hotkeyRegistered = Native.RegisterHotKey(_hwnd, HotkeyId, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, 'N');
        else if (!wanted && _hotkeyRegistered)
        {
            Native.UnregisterHotKey(_hwnd, HotkeyId);
            _hotkeyRegistered = false;
        }
    }

    private nint? OnMessage(uint msg, nint wParam, nint lParam)
    {
        if (msg == Native.WM_HOTKEY && wParam == HotkeyId)
        {
            ShowQuickAdd();
            return 0;
        }
        return _tray.Handle(msg, lParam, "Taskunja") ? 0 : null;
    }

    // ---- placement ------------------------------------------------------------------------

    private void RestorePlacement()
    {
        var s = _app.Settings.Current;
        var w = Math.Max(720, s.WindowWidth);
        var h = Math.Max(500, s.WindowHeight);
        if (s.WindowX != int.MinValue)
        {
            var rect = new RectInt32(s.WindowX, s.WindowY, w, h);
            var area = DisplayArea.GetFromRect(rect, DisplayAreaFallback.Nearest);
            if (area.WorkArea.Width > 0) AppWindow.MoveAndResize(rect);
        }
        else
        {
            AppWindow.Resize(new SizeInt32(w, h));
            var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
            AppWindow.Move(new PointInt32(area.X + (area.Width - AppWindow.Size.Width) / 2, area.Y + (area.Height - AppWindow.Size.Height) / 2));
        }
        if (s.WindowMaximized && AppWindow.Presenter is OverlappedPresenter p) p.Maximize();
    }

    private void SavePlacement()
    {
        if (AppWindow.Presenter is not OverlappedPresenter p) return;
        var maximized = p.State == OverlappedPresenterState.Maximized;
        if (p.State == OverlappedPresenterState.Minimized) return;
        _app.Settings.Update(s =>
        {
            s.WindowMaximized = maximized;
            if (!maximized)
            {
                s.WindowX = AppWindow.Position.X;
                s.WindowY = AppWindow.Position.Y;
                s.WindowWidth = AppWindow.Size.Width;
                s.WindowHeight = AppWindow.Size.Height;
            }
        });
    }

    public void Shutdown()
    {
        _exiting = true;
        SavePlacement();
        if (_hotkeyRegistered) Native.UnregisterHotKey(_hwnd, HotkeyId);
        _tray.Dispose();
        _quickAdd?.Close();
        Close();
    }
}
