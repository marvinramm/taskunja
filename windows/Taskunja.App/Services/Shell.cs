using Microsoft.Win32;

namespace Taskunja.App.Services;

/// <summary>Notification area icon with a native context menu (no extra window, no polling).</summary>
public sealed unsafe class TrayIcon : IDisposable
{
    private const uint CallbackMessage = Native.WM_APP + 1;
    private readonly nint _hwnd;
    private readonly nint _icon;
    private readonly uint _taskbarCreated;
    private bool _added;

    public event Action? OpenRequested;
    public event Action? NewTaskRequested;
    public event Action? SyncRequested;
    public event Action? ExitRequested;

    public TrayIcon(nint hwnd)
    {
        _hwnd = hwnd;
        _icon = Native.LoadImage(0, Path.Combine(AppContext.BaseDirectory, "Assets", "Taskunja.ico"), 1 /* IMAGE_ICON */, 16, 16, 0x10 /* LR_LOADFROMFILE */);
        _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    }

    private Native.NOTIFYICONDATAW Data(string tip)
    {
        var d = new Native.NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(Native.NOTIFYICONDATAW),
            hWnd = _hwnd,
            uID = 1,
            uFlags = Native.NIF_MESSAGE | Native.NIF_ICON | Native.NIF_TIP,
            uCallbackMessage = CallbackMessage,
            hIcon = _icon,
        };
        var span = new Span<char>(d.szTip, 127);
        tip.AsSpan(0, Math.Min(tip.Length, 127)).CopyTo(span);
        return d;
    }

    public void Show(string tooltip)
    {
        var d = Data(tooltip);
        _added = Native.Shell_NotifyIcon(_added ? Native.NIM_MODIFY : Native.NIM_ADD, &d) || _added;
    }

    public void SetTooltip(string tooltip)
    {
        if (!_added) return;
        var d = Data(tooltip);
        Native.Shell_NotifyIcon(Native.NIM_MODIFY, &d);
    }

    /// <summary>Called from the window hook; returns true if the message belonged to the tray icon.</summary>
    public bool Handle(uint msg, nint lParam, string tooltip)
    {
        if (msg == _taskbarCreated)
        {
            // Explorer restarted: add the icon again.
            _added = false;
            Show(tooltip);
            return true;
        }
        if (msg != CallbackMessage) return false;
        switch ((uint)(lParam & 0xFFFF))
        {
            case Native.WM_LBUTTONUP:
            case Native.WM_LBUTTONDBLCLK:
                OpenRequested?.Invoke();
                break;
            case Native.WM_RBUTTONUP:
            case Native.WM_CONTEXTMENU:
                ShowMenu();
                break;
        }
        return true;
    }

    private void ShowMenu()
    {
        var menu = Native.CreatePopupMenu();
        Native.AppendMenu(menu, Native.MF_STRING, 1, L.S("win_tray_open"));
        Native.AppendMenu(menu, Native.MF_STRING, 2, L.S("new_task") + "\tCtrl+Alt+N");
        Native.AppendMenu(menu, Native.MF_STRING, 3, L.S("sync_now"));
        Native.AppendMenu(menu, Native.MF_SEPARATOR, 0, null);
        Native.AppendMenu(menu, Native.MF_STRING, 4, L.S("win_tray_exit"));
        Native.GetCursorPos(out var p);
        Native.SetForegroundWindow(_hwnd); // required so the menu closes when clicking elsewhere
        var cmd = Native.TrackPopupMenuEx(menu, Native.TPM_RETURNCMD | Native.TPM_RIGHTBUTTON | Native.TPM_BOTTOMALIGN, p.X, p.Y, _hwnd, 0);
        Native.DestroyMenu(menu);
        switch (cmd)
        {
            case 1: OpenRequested?.Invoke(); break;
            case 2: NewTaskRequested?.Invoke(); break;
            case 3: SyncRequested?.Invoke(); break;
            case 4: ExitRequested?.Invoke(); break;
        }
    }

    public void Dispose()
    {
        if (_added)
        {
            var d = Data("");
            Native.Shell_NotifyIcon(Native.NIM_DELETE, &d);
            _added = false;
        }
        if (_icon != 0) Native.DestroyIcon(_icon);
    }
}

/// <summary>"Start with Windows" via the per-user Run key (no admin rights needed).</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "Taskunja";

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(Name, $"\"{Environment.ProcessPath}\" --background");
        else key.DeleteValue(Name, throwOnMissingValue: false);
    }
}
