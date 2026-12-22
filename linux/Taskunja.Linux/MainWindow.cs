using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Taskunja.App.Controls;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;
using Taskunja.App.Views;

namespace Taskunja.App;

public sealed class MainWindow : Window
{
    private readonly AppServices _app = AppServices.Instance;
    private readonly ContentControl _host = new() { HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Stretch };
    private QuickAddWindow? _quickAdd;
    private bool _exiting;
    private bool _toldAboutBackground;

    public DialogHost Dialogs { get; } = new();
    internal ShellView? Shell => _host.Content as ShellView;
    internal LoginView? Login => _host.Content as LoginView;

    public MainWindow()
    {
        Title = "Taskunja";
        Icon = LoadIcon();
        MinWidth = 720;
        MinHeight = 500;
        RestorePlacement();
        Content = new Panel { Children = { _host, Dialogs } };

        Palette.Dark = ActualThemeVariant == ThemeVariant.Dark;
        ActualThemeVariantChanged += (_, _) =>
        {
            var dark = ActualThemeVariant == ThemeVariant.Dark;
            if (dark == Palette.Dark) return;
            Palette.Dark = dark;
            if (Shell is { } shell) ShowContent(shell.CurrentTag); // brushes created in code use the new theme
        };
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e is not { Key: Key.Q, KeyModifiers: KeyModifiers.Control }) return;
            e.Handled = true;
            App.Current!.Quit();
        }, RoutingStrategies.Tunnel);
        Closing += (_, e) =>
        {
            if (_exiting) return;
            SavePlacement();
            if (e.CloseReason == WindowCloseReason.OSShutdown) return;
            e.Cancel = true;
            if (_app.Settings.Current.CloseToTray && _app.IsSignedIn) HideToBackground();
            else App.Current!.Quit();
        };
        // Destroyed from outside (e.g. xkill): a closed window cannot be shown again, so end instead of running invisibly.
        Closed += (_, _) => { if (!_exiting) App.Current?.Quit(); };
        ShowContent();
    }

    public static WindowIcon LoadIcon()
    {
        using var s = AssetLoader.Open(new Uri("avares://taskunja/Assets/Logo.png"));
        return new WindowIcon(s);
    }

    public static Bitmap LoadLogo()
    {
        using var s = AssetLoader.Open(new Uri("avares://taskunja/Assets/Logo.png"));
        return new Bitmap(s);
    }

    /// <summary>Shows the login or the main UI depending on the session.</summary>
    public void ShowContent(string? view = null)
    {
        Shell?.Dispose();
        if (_app.IsSignedIn) _host.Content = new ShellView(this, view);
        else
            _host.Content = new LoginView(onSignedIn: () =>
            {
                _app.SchedulePeriodic();
                ShowContent();
            });
    }

    public void ShowAndFocus(long taskId = 0)
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        _app.Updates.CheckSoon();
        if (taskId != 0) Shell?.OpenTask(taskId);
    }

    private void HideToBackground()
    {
        Shell?.CloseDetail(); // saves pending edits
        Hide();
        if (_toldAboutBackground) return;
        _toldAboutBackground = true;
        _app.Reminders.ShowInfo(L.S("win_still_running"));
    }

    public void ShowQuickAdd()
    {
        if (!_app.IsSignedIn) { ShowAndFocus(); return; }
        _quickAdd ??= new QuickAddWindow();
        _quickAdd.Open();
    }

    private void RestorePlacement()
    {
        var s = _app.Settings.Current;
        Width = Math.Max(MinWidth, s.WindowWidth);
        Height = Math.Max(MinHeight, s.WindowHeight);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        // Only if that place still exists (another monitor may have been unplugged).
        if (s.WindowX != int.MinValue && Screens.All.Any(m => m.WorkingArea.Contains(new PixelPoint(s.WindowX + 40, s.WindowY + 20))))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(s.WindowX, s.WindowY);
        }
        if (s.WindowMaximized) WindowState = WindowState.Maximized;
    }

    public void SavePlacement()
    {
        if (WindowState == WindowState.Minimized || !IsVisible) return;
        var maximized = WindowState != WindowState.Normal;
        _app.Settings.Update(s =>
        {
            s.WindowMaximized = maximized;
            if (maximized) return;
            (s.WindowX, s.WindowY) = (Position.X, Position.Y);
            (s.WindowWidth, s.WindowHeight) = ((int)ClientSize.Width, (int)ClientSize.Height);
        });
    }

    public void Shutdown()
    {
        SavePlacement();
        _exiting = true;
        Shell?.CloseDetail();
        Shell?.Dispose();
        _quickAdd?.CloseForReal();
        Close();
    }
}
