using System.Diagnostics;
using Taskunja.Core.Data;

namespace Taskunja.App.Services;

/// <summary>Files and folders of the Linux app (XDG base directories).</summary>
public static class LinuxPaths
{
    private const UnixFileMode Private = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    /// <summary>The AppImage file when started from one, otherwise null.</summary>
    public static string? AppImage => Environment.GetEnvironmentVariable("APPIMAGE") is { Length: > 0 } path && File.Exists(path) ? path : null;

    /// <summary>Portable mode: a file named "portable" next to the program keeps all data in ./data.</summary>
    private static string? PortableDir
    {
        get
        {
            var dir = AppImage is { } image ? Path.GetDirectoryName(image)! : AppContext.BaseDirectory;
            return File.Exists(Path.Combine(dir, "portable")) ? Path.Combine(dir, "data") : null;
        }
    }

    public static string DataDir => PortableDir ?? Path.Combine(Xdg("XDG_DATA_HOME", ".local/share"), "taskunja");
    public static string CacheDir => Path.Combine(PortableDir ?? Path.Combine(Xdg("XDG_CACHE_HOME", ".cache"), "taskunja"), "attachments");

    public static string Xdg(string variable, string fallback) =>
        Environment.GetEnvironmentVariable(variable) is { Length: > 0 } dir && Path.IsPathRooted(dir)
            ? dir
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), fallback);

    /// <summary>Command that starts Taskunja again (autostart entry, keyboard shortcut hint).</summary>
    public static string Executable => AppImage ?? (File.Exists("/usr/bin/taskunja") && AppContext.BaseDirectory.StartsWith("/usr/lib/taskunja", StringComparison.Ordinal)
        ? "/usr/bin/taskunja"
        : Environment.ProcessPath ?? "taskunja");

    public static void CreatePrivateDirectory(string dir)
    {
        Directory.CreateDirectory(dir, Private);
        File.SetUnixFileMode(dir, Private); // may have existed with other permissions
    }

    public static ISecretProtector CreateProtector(string dataDir)
    {
        CreatePrivateDirectory(dataDir);
        return new SecretProtector(dataDir, useKeyring: !Program.Demo && PortableDir is null);
    }

    public static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo("xdg-open") { ArgumentList = { target }, UseShellExecute = false })?.Dispose(); }
        catch (Exception e) { LogError(e); }
    }

    public static void LogError(Exception e)
    {
        try { File.AppendAllText(Path.Combine(DataDir, "error.log"), $"{DateTime.Now:O} {e}\n\n"); } catch (Exception) { }
    }
}

/// <summary>"Start at login" via an XDG autostart entry.</summary>
public static class Autostart
{
    private static string FilePath => Path.Combine(LinuxPaths.Xdg("XDG_CONFIG_HOME", ".config"), "autostart", Program.AppId + ".desktop");

    public static bool IsEnabled => File.Exists(FilePath);

    public static void Set(bool enabled)
    {
        if (!enabled)
        {
            File.Delete(FilePath);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, $"""
            [Desktop Entry]
            Type=Application
            Name=Taskunja
            Exec={Quote(LinuxPaths.Executable)} --background
            Icon={Program.AppId}
            Terminal=false
            X-GNOME-Autostart-enabled=true

            """);
    }

    /// <summary>Quoting rules of the Desktop Entry specification.</summary>
    internal static string Quote(string path)
    {
        var s = path.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$").Replace("%", "%%");
        return "\"" + s.Replace("\\", "\\\\") + "\"";
    }
}
