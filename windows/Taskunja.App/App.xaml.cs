using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Taskunja.App.Services;

namespace Taskunja.App;

public partial class App : Application
{
    public static new App? Current { get; private set; }
    public AppServices Services { get; }
    public MainWindow? Window { get; private set; }
    public DispatcherQueue Dispatcher { get; }

    public App()
    {
        Current = this;
        Dispatcher = DispatcherQueue.GetForCurrentThread();
        Services = new AppServices();
        L.Init(Services.Settings.Current.Language);
        // App wide theme so popups, dialogs and resources looked up in code all match.
        switch (Services.Settings.Current.Theme)
        {
            case "light": RequestedTheme = ApplicationTheme.Light; break;
            case "dark": RequestedTheme = ApplicationTheme.Dark; break;
        }
        InitializeComponent();
        // Keep the tray app alive on unexpected UI errors, but leave a trace for bug reports.
        UnhandledException += (_, e) =>
        {
            e.Handled = true;
            try { File.AppendAllText(Path.Combine(Services.DataDir, "error.log"), $"{DateTime.Now:O} {e.Exception}\n\n"); } catch (Exception) { }
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Services.Start();
        Window = new MainWindow();
        Services.Reminders.Invoked += (action, id) => Dispatcher.TryEnqueue(() =>
        {
            if (action == "open") Window.ShowAndFocus(id);
            else if (action == "update") _ = Window.InstallUpdateAsync();
        });

        var launch = AppInstance.GetCurrent().GetActivatedEventArgs();
        if (Program.NotificationArguments(launch) is { } toastArgs)
        {
            Services.Reminders.Handle(toastArgs);
            if (toastArgs.TryGetValue("action", out var a) && a != "open") return; // button click: no window (update shows it itself)
        }
        if (Program.StartInBackground && Services.IsSignedIn) Window.HideToTray(initial: true);
        else Window.Activate();
        Services.Updater.CheckAfterStart();
    }

    /// <summary>A second instance was started or a notification was clicked while running.</summary>
    public void OnRedirectedActivation(AppActivationArguments e) => Dispatcher.TryEnqueue(() =>
    {
        if (Program.NotificationArguments(e) is { } toastArgs)
        {
            Services.Reminders.Handle(toastArgs);
            return;
        }
        Window?.ShowAndFocus();
    });

    public void Quit()
    {
        Window?.Shutdown();
        Services.Dispose();
        Exit();
    }
}
