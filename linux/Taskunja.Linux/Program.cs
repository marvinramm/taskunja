using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Taskunja.App.Services;

[assembly: SupportedOSPlatform("linux")]

namespace Taskunja.App;

public static class Program
{
    public const string AppId = "io.github.marvinramm.taskunja";

    /// <summary>Started at login: stay in the background.</summary>
    public static bool StartInBackground { get; private set; }

    /// <summary>"--demo": sample data, separate data folder, no network.</summary>
    public static bool Demo { get; internal set; }

    /// <summary>Options like --view=upcoming --open=103 --theme=dark --lang=de (demo/screenshots).</summary>
    public static Dictionary<string, string> Options { get; } = [];

    /// <summary>What a second start asks the running app to do; also used for the first start.</summary>
    internal static string Command { get; private set; } = "show";

    internal static SingleInstance? Instance { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--version"))
        {
            Console.WriteLine($"Taskunja {UpdateService.Current.ToString(3)}");
            return 0;
        }
        if (args.Contains("--help") || args.Contains("-h"))
        {
            Console.WriteLine("""
                Usage: taskunja [option]
                  --quick-add    open the small window for a new task (for a keyboard shortcut)
                  --background   start without a window
                  --quit         end the running app
                  --demo         sample data, no network
                  --version      print the version
                """);
            return 0;
        }

        StartInBackground = args.Contains("--background");
        Demo = args.Contains("--demo");
        foreach (var a in args.Where(a => a.StartsWith("--") && a.Contains('=')))
        {
            var i = a.IndexOf('=');
            Options[a[2..i]] = a[(i + 1)..];
        }
        Command = args.Contains("--quick-add") ? "quick-add" : args.Contains("--quit") ? "quit" : StartInBackground ? "none" : "show";

        // Single instance: a second start only passes its command on.
        Instance = SingleInstance.Acquire(Demo ? "taskunja-demo" : "taskunja", Command);
        if (Instance is null || Command == "quit") return 0;

        LoadCursorLibrary();
        try { return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, Avalonia.Controls.ShutdownMode.OnExplicitShutdown); }
        catch (Exception e)
        {
            LinuxPaths.LogError(e);
            Console.Error.WriteLine($"Taskunja could not start: {e.Message}");
            return 1;
        }
        finally { Instance.Dispose(); }
    }

    /// <summary>
    /// libX11 loads libXcursor on its own and tries that only once. On NixOS it does not find the library
    /// and falls back to the tiny X11 cursor without theme and size. Once the library is loaded, libX11 finds it.
    /// Must run before Avalonia opens the display.
    /// </summary>
    internal static bool LoadCursorLibrary() => NativeLibrary.TryLoad("libXcursor.so.1", typeof(Program).Assembly, null, out _);

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .With(new X11PlatformOptions { WmClass = AppId });
}
