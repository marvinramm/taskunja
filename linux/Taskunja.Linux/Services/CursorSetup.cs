using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Taskunja.App.Services;

/// <summary>Makes sure the app gets the mouse cursor of the desktop, not the tiny one built into X11.</summary>
internal static class CursorSetup
{
    /// <summary>Must run before Avalonia opens the display, because theme and size are read only once.</summary>
    public static void Prepare(bool background)
    {
        LoadLibrary();
        if (!NeedsSettings(Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP"),
                Environment.GetEnvironmentVariable("XCURSOR_THEME"), Environment.GetEnvironmentVariable("XCURSOR_SIZE"))) return;
        WaitForSettings(ReadResources, background ? TimeSpan.FromSeconds(30) : TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(200));
    }

    /// <summary>
    /// libX11 loads libXcursor on its own and tries that only once. On NixOS it does not find the library
    /// and falls back to the tiny X11 cursor without theme and size. Once the library is loaded, libX11 finds it.
    /// </summary>
    internal static bool LoadLibrary() => NativeLibrary.TryLoad("libXcursor.so.1", typeof(CursorSetup).Assembly, null, out _);

    /// <summary>GNOME always sets theme and size, but at login the app may be faster. Other desktops may never set them.</summary>
    internal static bool NeedsSettings(string? desktop, string? theme, string? size) =>
        (desktop ?? "").Split(':').Contains("GNOME", StringComparer.OrdinalIgnoreCase)
        && (string.IsNullOrEmpty(theme) || string.IsNullOrEmpty(size));

    internal static bool HasSettings(string resources)
    {
        var lines = resources.Split('\n');
        return lines.Any(l => l.StartsWith("Xcursor.theme:")) && lines.Any(l => l.StartsWith("Xcursor.size:"));
    }

    /// <summary>Returns false if the settings did not arrive in time. <paramref name="read"/> gives null without a display.</summary>
    internal static bool WaitForSettings(Func<string?> read, TimeSpan limit, TimeSpan pause)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            if (read() is not { } resources) return false;
            if (HasSettings(resources)) return true;
            if (watch.Elapsed >= limit) return false;
            Thread.Sleep(pause);
        }
    }

    /// <summary>The settings are sent when a connection is opened, so every look needs a new one.</summary>
    private static string? ReadResources()
    {
        try
        {
            var display = XOpenDisplay(0);
            if (display == 0) return null;
            try { return Marshal.PtrToStringUTF8(XResourceManagerString(display)) ?? ""; }
            finally { _ = XCloseDisplay(display); }
        }
        catch (DllNotFoundException) { return null; }
    }

    [DllImport("libX11.so.6")] private static extern nint XOpenDisplay(nint name);
    [DllImport("libX11.so.6")] private static extern nint XResourceManagerString(nint display);
    [DllImport("libX11.so.6")] private static extern int XCloseDisplay(nint display);
}
