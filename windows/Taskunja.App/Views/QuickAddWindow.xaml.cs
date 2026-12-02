using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Taskunja.App.Services;
using Windows.Graphics;

namespace Taskunja.App.Views;

/// <summary>Small always-on-top window for adding a task from anywhere (Ctrl+Alt+N or tray).</summary>
public sealed partial class QuickAddWindow : Window
{
    private readonly AppServices _app = AppServices.Instance;

    public QuickAddWindow()
    {
        InitializeComponent();
        SystemBackdrop = new DesktopAcrylicBackdrop();
        ExtendsContentIntoTitleBar = true;
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Taskunja.ico"));
        AppWindow.IsShownInSwitchers = false;
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.IsAlwaysOnTop = true;
            p.IsResizable = false;
            p.IsMaximizable = false;
            p.IsMinimizable = false;
            p.SetBorderAndTitleBar(true, false);
        }
        Root.RequestedTheme = _app.Settings.Current.Theme switch { "light" => ElementTheme.Light, "dark" => ElementTheme.Dark, _ => ElementTheme.Default };
        Box.Created += _ =>
        {
            Confirmation.Text = "✓ " + L.S("task_created");
            var timer = DispatcherQueue.CreateTimer();
            timer.Interval = TimeSpan.FromMilliseconds(700);
            timer.IsRepeating = false;
            timer.Tick += (_, _) => Hide();
            timer.Start();
        };
        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated) Hide();
        };
        AppWindow.Closing += (_, e) => { e.Cancel = true; Hide(); };
    }

    public void ShowCentered()
    {
        var area = DisplayArea.GetFromPoint(GetCursor(), DisplayAreaFallback.Primary).WorkArea;
        var scale = Native.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        var w = (int)(620 * scale);
        var h = (int)(150 * scale);
        AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - w) / 2, area.Y + area.Height / 4, w, h));
        Confirmation.Text = "";
        AppWindow.Show();
        Activate();
        Native.SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
        Box.FocusInput("");
    }

    private static PointInt32 GetCursor() => Native.GetCursorPos(out var p) ? new PointInt32(p.X, p.Y) : new PointInt32(0, 0);

    private void Hide() => AppWindow.Hide();

    private void Root_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Escape) Hide();
    }
}
