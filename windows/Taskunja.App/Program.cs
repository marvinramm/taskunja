using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Microsoft.Windows.AppNotifications;

namespace Taskunja.App;

public static class Program
{
    /// <summary>Started via "Start with Windows": stay in the tray.</summary>
    public static bool StartInBackground { get; private set; }

    /// <summary>"--demo": sample data, separate data folder, no network.</summary>
    public static bool Demo { get; private set; }

    /// <summary>Options like --view=upcoming --open=103 --theme=dark --backdrop=none --lang=de (demo/screenshots).</summary>
    public static Dictionary<string, string> Options { get; } = [];

    [STAThread]
    public static int Main(string[] args)
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        StartInBackground = args.Contains("--background");
        Demo = args.Contains("--demo");
        foreach (var a in args.Where(a => a.StartsWith("--") && a.Contains('=')))
        {
            var i = a.IndexOf('=');
            Options[a[2..i]] = a[(i + 1)..];
        }

        // Single instance: a second start only brings the existing window to the front.
        var main = AppInstance.FindOrRegisterForKey(Demo ? "Taskunja.Demo" : "Taskunja.Main");
        if (!main.IsCurrent)
        {
            var activation = AppInstance.GetCurrent().GetActivatedEventArgs();
            Task.Run(() => main.RedirectActivationToAsync(activation).AsTask()).Wait();
            return 0;
        }
        main.Activated += (_, e) => App.Current?.OnRedirectedActivation(e);

        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
        return 0;
    }

    /// <summary>Arguments of a notification that launched or re-activated the app.</summary>
    public static IDictionary<string, string>? NotificationArguments(AppActivationArguments e) =>
        e.Kind == ExtendedActivationKind.AppNotification && e.Data is AppNotificationActivatedEventArgs n ? n.Arguments : null;
}
