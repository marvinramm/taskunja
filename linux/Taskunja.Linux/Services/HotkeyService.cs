using System.Runtime.InteropServices;
using Tmds.DBus.Protocol;

namespace Taskunja.App.Services;

public enum HotkeyState { Off, Active, Unavailable }

/// <summary>
/// Global shortcut Ctrl+Alt+N. X11: a key grab. Wayland: the GlobalShortcuts portal (GNOME 48+, KDE Plasma),
/// which asks the user once. Where neither works, "taskunja --quick-add" can be bound in the system settings.
/// </summary>
internal sealed class HotkeyService(Action pressed) : IDisposable
{
    private readonly Lock _lock = new();
    private IDisposable? _active;
    private bool _wanted;

    public HotkeyState State { get; private set; }

    public static bool IsWayland =>
        Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland" || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));

    public void Enable(bool wanted)
    {
        lock (_lock)
        {
            if (wanted == _wanted) return;
            _wanted = wanted;
            _active?.Dispose();
            _active = null;
            State = HotkeyState.Off;
            if (!wanted) return;
            if (!IsWayland)
            {
                _active = X11Hotkey.TryCreate(pressed);
                State = _active is null ? HotkeyState.Unavailable : HotkeyState.Active;
                return;
            }
        }
        _ = EnablePortalAsync();
    }

    private async Task EnablePortalAsync()
    {
        IDisposable? portal = null;
        try { portal = await PortalHotkey.CreateAsync(pressed).ConfigureAwait(false); }
        catch (Exception) { /* no portal, not supported or declined */ }
        lock (_lock)
        {
            if (!_wanted || _active is not null) { portal?.Dispose(); return; }
            _active = portal;
            State = portal is null ? HotkeyState.Unavailable : HotkeyState.Active;
        }
    }

    public void Dispose()
    {
        lock (_lock) { _wanted = false; _active?.Dispose(); _active = null; }
    }
}

/// <summary>Key grab on its own X connection and thread; sleeps in poll() until the key is pressed.</summary>
internal sealed unsafe partial class X11Hotkey : IDisposable
{
    private const uint ControlMask = 4, Mod1Mask = 8, LockMask = 2, Mod2Mask = 16;
    private const int KeyPress = 2;

    [LibraryImport("libX11.so.6")] private static partial nint XOpenDisplay(nint name);
    [LibraryImport("libX11.so.6")] private static partial int XCloseDisplay(nint display);
    [LibraryImport("libX11.so.6")] private static partial nint XDefaultRootWindow(nint display);
    [LibraryImport("libX11.so.6")] private static partial byte XKeysymToKeycode(nint display, nuint keysym);
    [LibraryImport("libX11.so.6")] private static partial int XGrabKey(nint display, int keycode, uint modifiers, nint window, int ownerEvents, int pointerMode, int keyboardMode);
    [LibraryImport("libX11.so.6")] private static partial int XPending(nint display);
    [LibraryImport("libX11.so.6")] private static partial int XNextEvent(nint display, long* xevent);
    [LibraryImport("libX11.so.6")] private static partial int XConnectionNumber(nint display);
    [LibraryImport("libX11.so.6")] private static partial int XSync(nint display, int discard);
    [LibraryImport("libc")] private static partial int pipe(int* fds);
    [LibraryImport("libc")] private static partial int close(int fd);
    [LibraryImport("libc")] private static partial int poll(PollFd* fds, nuint count, int timeout);

    [StructLayout(LayoutKind.Sequential)]
    private struct PollFd { public int Fd; public short Events; public short Revents; }

    private readonly nint _display;
    private readonly int _stopRead, _stopWrite;

    private X11Hotkey(nint display, Action pressed)
    {
        _display = display;
        var fds = stackalloc int[2];
        pipe(fds);
        (_stopRead, _stopWrite) = (fds[0], fds[1]);
        new Thread(() => Loop(pressed)) { IsBackground = true, Name = "Hotkey" }.Start();
    }

    public static X11Hotkey? TryCreate(Action pressed)
    {
        try
        {
            var display = XOpenDisplay(0);
            if (display == 0) return null;
            var key = XKeysymToKeycode(display, 'n');
            if (key == 0) { XCloseDisplay(display); return null; }
            // Caps Lock and Num Lock count as modifiers, so grab all combinations.
            foreach (var extra in new[] { 0u, LockMask, Mod2Mask, LockMask | Mod2Mask })
                XGrabKey(display, key, ControlMask | Mod1Mask | extra, XDefaultRootWindow(display), 0, 1, 1);
            XSync(display, 0);
            return new X11Hotkey(display, pressed);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return null; }
    }

    private void Loop(Action pressed)
    {
        var xevent = stackalloc long[24]; // sizeof(XEvent)
        var fds = stackalloc PollFd[2];
        fds[0] = new PollFd { Fd = XConnectionNumber(_display), Events = 1 };
        fds[1] = new PollFd { Fd = _stopRead, Events = 1 };
        while (true)
        {
            while (XPending(_display) > 0)
            {
                XNextEvent(_display, xevent);
                if (*(int*)xevent == KeyPress) pressed();
            }
            poll(fds, 2, -1);
            if (fds[1].Revents != 0 || (fds[0].Revents & 0x18) != 0) break; // stopped or X server gone
        }
        close(_stopRead);
        if (fds[1].Revents != 0) XCloseDisplay(_display); // also releases the grab
    }

    public void Dispose() => close(_stopWrite);
}

/// <summary>org.freedesktop.portal.GlobalShortcuts for Wayland sessions.</summary>
internal sealed class PortalHotkey : IDisposable
{
    private const string Service = "org.freedesktop.portal.Desktop", Root = "/org/freedesktop/portal/desktop";
    private const string Shortcuts = "org.freedesktop.portal.GlobalShortcuts", ShortcutId = "quick-add";

    private readonly DBusConnection _bus;
    private PortalHotkey(DBusConnection bus) => _bus = bus;

    public static async Task<PortalHotkey> CreateAsync(Action pressed)
    {
        var bus = new DBusConnection(DBusAddress.Session ?? throw new InvalidOperationException("No session bus"));
        try
        {
            await bus.ConnectAsync().ConfigureAwait(false);
            // Tells the portal which app this is (needed outside of Flatpak; older portals do not have it).
            try { await bus.CallMethodAsync(Register(bus)).ConfigureAwait(false); } catch (DBusErrorReplyException) { }

            var results = await RequestAsync(bus, token => CreateSession(bus, token)).ConfigureAwait(false);
            var session = results["session_handle"].GetString();
            await bus.AddMatchAsync(new MatchRule { Type = MessageType.Signal, Path = Root, Interface = Shortcuts, Member = "Activated" },
                static (Message m, object? _) =>
                {
                    var r = m.GetBodyReader();
                    return (Session: r.ReadObjectPathAsString(), Id: r.ReadString());
                },
                (Notification<(string Session, string Id)> n) => { if (n.HasValue && n.Value.Session == session && n.Value.Id == ShortcutId) pressed(); },
                false).ConfigureAwait(false);
            await RequestAsync(bus, token => Bind(bus, session, token)).ConfigureAwait(false);
            return new PortalHotkey(bus);
        }
        catch { bus.Dispose(); throw; }
    }

    /// <summary>Portal calls answer with a "Response" signal on a request object.</summary>
    private static async Task<Dictionary<string, VariantValue>> RequestAsync(DBusConnection bus, Func<string, MessageBuffer> call)
    {
        var token = "taskunja" + Guid.NewGuid().ToString("N");
        var path = $"{Root}/request/{bus.UniqueName!.TrimStart(':').Replace('.', '_')}/{token}";
        var done = new TaskCompletionSource<(uint Code, Dictionary<string, VariantValue> Results)>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var watch = await bus.AddMatchAsync(new MatchRule { Type = MessageType.Signal, Path = path, Interface = "org.freedesktop.portal.Request", Member = "Response" },
            static (Message m, object? _) =>
            {
                var r = m.GetBodyReader();
                return (r.ReadUInt32(), r.ReadDictionaryOfStringToVariantValue());
            },
            (Notification<(uint, Dictionary<string, VariantValue>)> n) => { if (n.HasValue) done.TrySetResult(n.Value); }, false).ConfigureAwait(false);
        await bus.CallMethodAsync(call(token)).ConfigureAwait(false);
        var (code, results) = await done.Task.WaitAsync(TimeSpan.FromMinutes(5)).ConfigureAwait(false);
        return code == 0 ? results : throw new OperationCanceledException("Declined");
    }

    private static MessageBuffer Register(DBusConnection bus)
    {
        using var w = bus.GetMessageWriter();
        w.WriteMethodCallHeader(Service, Root, "org.freedesktop.host.portal.Registry", "Register", "sa{sv}");
        w.WriteString(Program.AppId);
        w.WriteDictionary(new Dictionary<string, VariantValue>());
        return w.CreateMessage();
    }

    private static MessageBuffer CreateSession(DBusConnection bus, string token)
    {
        using var w = bus.GetMessageWriter();
        w.WriteMethodCallHeader(Service, Root, Shortcuts, "CreateSession", "a{sv}");
        w.WriteDictionary(new Dictionary<string, VariantValue> { ["handle_token"] = token, ["session_handle_token"] = token });
        return w.CreateMessage();
    }

    private static MessageBuffer Bind(DBusConnection bus, string session, string token)
    {
        using var w = bus.GetMessageWriter();
        w.WriteMethodCallHeader(Service, Root, Shortcuts, "BindShortcuts", "oa(sa{sv})sa{sv}");
        w.WriteObjectPath(session);
        var list = w.WriteArrayStart(DBusType.Struct);
        w.WriteStructureStart();
        w.WriteString(ShortcutId);
        w.WriteDictionary(new Dictionary<string, VariantValue> { ["description"] = L.S("new_task"), ["preferred_trigger"] = "CTRL+ALT+n" });
        w.WriteArrayEnd(list);
        w.WriteString("");
        w.WriteDictionary(new Dictionary<string, VariantValue> { ["handle_token"] = token });
        return w.CreateMessage();
    }

    public void Dispose() => _bus.Dispose();
}
