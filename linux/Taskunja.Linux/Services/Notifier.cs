using System.Collections.Concurrent;
using Tmds.DBus.Protocol;

namespace Taskunja.App.Services;

/// <summary>Desktop notifications with buttons (org.freedesktop.Notifications).</summary>
internal sealed class Notifier : IDisposable
{
    private const string Service = "org.freedesktop.Notifications", ObjectPath = "/org/freedesktop/Notifications";

    private readonly ConcurrentDictionary<uint, Action<string>> _handlers = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DBusConnection? _bus;
    private bool _markup;

    private async Task<DBusConnection> ConnectAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_bus is not null) return _bus;
            var bus = new DBusConnection(DBusAddress.Session ?? throw new InvalidOperationException("No session bus"));
            try
            {
                await bus.ConnectAsync().ConfigureAwait(false);
                await bus.AddMatchAsync(Rule("ActionInvoked"), static (Message m, object? _) =>
                {
                    var r = m.GetBodyReader();
                    return (Id: r.ReadUInt32(), Action: r.ReadString());
                }, (Notification<(uint Id, string Action)> n) =>
                {
                    if (n.HasValue && _handlers.TryRemove(n.Value.Id, out var handler)) handler(n.Value.Action);
                }, false).ConfigureAwait(false);
                await bus.AddMatchAsync(Rule("NotificationClosed"), static (Message m, object? _) =>
                {
                    var r = m.GetBodyReader();
                    return (Id: r.ReadUInt32(), Reason: r.ReadUInt32());
                }, (Notification<(uint Id, uint Reason)> n) =>
                {
                    // Reason 1 = expired: some desktops keep it in the history, where the buttons still work.
                    if (n.HasValue && n.Value.Reason is 2 or 3) _ = ForgetSoonAsync(n.Value.Id);
                }, false).ConfigureAwait(false);
                _markup = (await bus.CallMethodAsync(Capabilities(bus), static (Message m, object? _) => m.GetBodyReader().ReadArrayOfString()).ConfigureAwait(false))
                    .Contains("body-markup");
            }
            catch { bus.Dispose(); throw; }
            // Connection lost (e.g. bus restart): connect again for the next notification.
            _ = bus.DisconnectedAsync().ContinueWith(_ => Interlocked.CompareExchange(ref _bus, null, bus), TaskScheduler.Default);
            return _bus = bus;
        }
        finally { _gate.Release(); }
    }

    /// <summary>"Closed" can arrive just before "ActionInvoked".</summary>
    private async Task ForgetSoonAsync(uint id)
    {
        await Task.Delay(2000).ConfigureAwait(false);
        _handlers.TryRemove(id, out _);
    }

    private static MatchRule Rule(string member) => new() { Type = MessageType.Signal, Path = ObjectPath, Interface = Service, Member = member };

    private static MessageBuffer Capabilities(DBusConnection bus)
    {
        using var w = bus.GetMessageWriter();
        w.WriteMethodCallHeader(Service, ObjectPath, Service, "GetCapabilities");
        return w.CreateMessage();
    }

    /// <param name="actions">Pairs of key and label; the key "default" is a click on the notification itself.</param>
    /// <returns>false when the desktop has no notification service.</returns>
    public async Task<bool> ShowAsync(string title, string body, (string Key, string Label)[] actions, Action<string> onAction, bool sticky)
    {
        try
        {
            var bus = await ConnectAsync().ConfigureAwait(false);
            var id = await bus.CallMethodAsync(Notify(bus), static (Message m, object? _) => m.GetBodyReader().ReadUInt32()).ConfigureAwait(false);
            if (actions.Length > 0) _handlers[id] = onAction;
            return true;
        }
        catch (Exception e)
        {
            LinuxPaths.LogError(e);
            return false;
        }

        MessageBuffer Notify(DBusConnection bus)
        {
            using var w = bus.GetMessageWriter();
            w.WriteMethodCallHeader(Service, ObjectPath, Service, "Notify", "susssasa{sv}i");
            w.WriteString("Taskunja");
            w.WriteUInt32(0);
            w.WriteString(Path.Combine(AppContext.BaseDirectory, "Assets", "Logo.png"));
            w.WriteString(title);
            w.WriteString(_markup ? Escape(body) : body);
            w.WriteArray(actions.SelectMany(a => new[] { a.Key, a.Label }).ToArray());
            w.WriteDictionary(new Dictionary<string, VariantValue>
            {
                ["desktop-entry"] = Program.AppId,
                ["urgency"] = (byte)1,
            });
            w.WriteInt32(sticky ? 0 : -1); // 0 = stays until the user reacts (if the desktop supports it)
            return w.CreateMessage();
        }
    }

    internal static string Escape(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    public void Dispose() => _bus?.Dispose();
}
