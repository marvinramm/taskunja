using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Taskunja.App.Services;

namespace Taskunja.App;

public partial class App : Application
{
    public static new App? Current { get; private set; }
    public AppServices Services { get; private set; } = null!;
    public MainWindow? Window { get; private set; }

    private TrayIcon? _tray;
    private HotkeyService? _hotkey;
    private bool _quitting;

    public override void Initialize()
    {
        Current = this;
        AvaloniaXamlLoader.Load(this);
        Services = new AppServices();
        L.Init(Services.Settings.Current.Language);
        // Texts of the built-in controls
        Resources["StringTextFlyoutCutText"] = L.S("lnx_cut");
        Resources["StringTextFlyoutCopyText"] = L.S("lnx_copy");
        Resources["StringTextFlyoutPasteText"] = L.S("lnx_paste");
        Resources["StringTimePickerHourText"] = L.S("lnx_hour");
        Resources["StringTimePickerMinuteText"] = L.S("lnx_minute");
        ApplyTheme();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Keep the background app alive on unexpected UI errors, but leave a trace for bug reports.
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                e.Handled = true;
                LinuxPaths.LogError(e.Exception);
            };
            desktop.ShutdownRequested += (_, _) => Window?.SavePlacement(); // session end

            Services.Start();
            Window = new MainWindow();
            Services.Reminders.Invoked += (action, id) => Dispatcher.UIThread.Post(() =>
            {
                if (action == "open") Window.ShowAndFocus(id);
            });
            Program.Instance?.Listen(command => Dispatcher.UIThread.Post(() => Run(command)));
            CreateTray();
            _hotkey = new HotkeyService(() => Dispatcher.UIThread.Post(Window.ShowQuickAdd));
            UpdateHotkey();
            Services.Settings.Changed += UpdateHotkey;

            if (Program.StartInBackground && !Services.IsSignedIn) Window.ShowAndFocus();
            else Run(Program.Command);
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>A command from this or a second start of Taskunja.</summary>
    private void Run(string command)
    {
        switch (command)
        {
            case "show": Window?.ShowAndFocus(); break;
            case "quick-add": Window?.ShowQuickAdd(); break;
            case "quit": Quit(); break;
        }
    }

    public void ApplyTheme() => RequestedThemeVariant = Services.Settings.Current.Theme switch
    {
        "light" => ThemeVariant.Light,
        "dark" => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };

    public HotkeyState HotkeyState => _hotkey?.State ?? HotkeyState.Off;

    private void UpdateHotkey() => _hotkey?.Enable(Services.Settings.Current.GlobalHotkey && Services.IsSignedIn);

    private void CreateTray()
    {
        NativeMenuItem Item(string text, Action action)
        {
            var item = new NativeMenuItem(text);
            item.Click += (_, _) => action();
            return item;
        }
        using var icon = AssetLoader.Open(new Uri("avares://taskunja/Assets/Logo.png"));
        _tray = new TrayIcon
        {
            Icon = new WindowIcon(icon),
            ToolTipText = "Taskunja",
            Menu =
            [
                Item(L.S("win_tray_open"), () => Window?.ShowAndFocus()),
                Item(L.S("new_task"), () => Window?.ShowQuickAdd()),
                Item(L.S("sync_now"), () => _ = Services.SyncNowAsync()),
                new NativeMenuItemSeparator(),
                Item(L.S("win_tray_exit"), Quit),
            ],
        };
        _tray.Clicked += (_, _) => Window?.ShowAndFocus();
        TrayIcon.SetIcons(this, [_tray]);
    }

    public void Quit()
    {
        if (_quitting) return;
        _quitting = true;
        Window?.Shutdown();
        _hotkey?.Dispose();
        _tray?.Dispose();
        Services.Dispose();
        (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }
}
