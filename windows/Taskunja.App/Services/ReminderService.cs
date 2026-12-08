using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Taskunja.Core;
using Taskunja.Core.Logic;

namespace Taskunja.App.Services;

/// <summary>
/// Shows Windows notifications for reminders and due dates. Uses a single timer that always points at the
/// next upcoming reminder – no polling, no CPU use while waiting.
/// </summary>
public sealed class ReminderService(AppServices app) : IDisposable
{
    private Timer? _timer;
    private readonly HashSet<string> _shown = [];
    private DateTimeOffset _lastCheck = DateTimeOffset.Now.AddMinutes(-1);
    private readonly Lock _lock = new();
    private bool _registered;

    /// <summary>Invoked on a background thread when a notification button or body is clicked.</summary>
    public event Action<string, long>? Invoked;

    public void Start()
    {
        try
        {
            AppNotificationManager.Default.NotificationInvoked += (_, args) => Handle(args.Arguments);
            AppNotificationManager.Default.Register("Taskunja", new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "Logo.png")));
            _registered = true;
        }
        catch (Exception) { /* notifications unavailable (e.g. restricted environment) */ }
        _timer = new Timer(_ => Tick(), null, Timeout.Infinite, Timeout.Infinite);
        app.Repo.Changed += Reschedule;
        Reschedule();
    }

    public void Handle(IDictionary<string, string> args)
    {
        if (!args.TryGetValue("action", out var action)) return;
        var id = args.TryGetValue("task", out var t) && long.TryParse(t, out var v) ? app.Repo.Resolve(v) : 0;
        switch (action)
        {
            case "done": app.Repo.SetDone(id, true); break;
            case "snooze15": app.Repo.Snooze(id, 15); break;
            case "snooze60": app.Repo.Snooze(id, 60); break;
            case "update": _ = app.Updates.InstallAsync(); break;
        }
        Invoked?.Invoke(action, id);
    }

    private IEnumerable<(TaskItem Task, DateTimeOffset At)> Upcoming()
    {
        var s = app.Settings.Current;
        if (!s.Notifications) yield break;
        foreach (var t in TaskFilters.Open(app.Repo.Tasks()))
        {
            var any = false;
            foreach (var r in t.Reminders)
            {
                if (r.Resolve(t) is { } at) { any = true; yield return (t, at); }
            }
            if (!any && s.DueNotifications && t.DueDate is { } due) yield return (t, due);
        }
    }

    private void Reschedule()
    {
        var now = DateTimeOffset.Now;
        var next = Upcoming().Where(x => x.At > now).Select(x => (DateTimeOffset?)x.At).Min();
        var delay = next is null ? Timeout.InfiniteTimeSpan : TimeSpan.FromMilliseconds(Math.Clamp((next.Value - now).TotalMilliseconds, 0, int.MaxValue - 1));
        _timer?.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private void Tick()
    {
        var now = DateTimeOffset.Now;
        List<(TaskItem Task, DateTimeOffset At)> due;
        lock (_lock)
        {
            due = Upcoming().Where(x => x.At > _lastCheck && x.At <= now.AddSeconds(1))
                .Where(x => _shown.Add($"{x.Task.Id}@{x.At.ToUnixTimeSeconds()}")).ToList();
            _lastCheck = now;
        }
        foreach (var (task, _) in due) Show(task);
        Reschedule();
    }

    private void Show(TaskItem task)
    {
        if (!_registered) return;
        var subtitle = task.DueDate is { } d ? L.F("due_at", L.Friendly(d)) : "";
        var desc = HtmlText.ToPlain(task.Description);
        var builder = new AppNotificationBuilder()
            .AddArgument("action", "open")
            .AddArgument("task", task.Id.ToString())
            .AddText(task.Title)
            .AddText(string.IsNullOrEmpty(desc) ? subtitle : $"{subtitle}\n{(desc.Length > 120 ? desc[..120] + "…" : desc)}")
            .AddButton(new AppNotificationButton(L.S("action_done")).AddArgument("action", "done").AddArgument("task", task.Id.ToString()))
            .AddButton(new AppNotificationButton(L.S("action_snooze_15")).AddArgument("action", "snooze15").AddArgument("task", task.Id.ToString()))
            .AddButton(new AppNotificationButton(L.S("action_snooze_60")).AddArgument("action", "snooze60").AddArgument("task", task.Id.ToString()))
            .SetScenario(AppNotificationScenario.Reminder);
        try { AppNotificationManager.Default.Show(builder.BuildNotification()); } catch (Exception) { }
    }

    public void ShowInfo(string text) => ShowNotification(new AppNotificationBuilder().AddText("Taskunja").AddText(text));

    /// <summary>Shows a notification; false when it could not be shown (not registered, or turned off in Windows).</summary>
    public bool ShowNotification(AppNotificationBuilder builder)
    {
        if (!_registered) return false;
        try
        {
            if (AppNotificationManager.Default.Setting != AppNotificationSetting.Enabled) return false;
            AppNotificationManager.Default.Show(builder.BuildNotification());
            return true;
        }
        catch (Exception) { return false; }
    }

    public void Dispose()
    {
        _timer?.Dispose();
        if (_registered)
        {
            try { AppNotificationManager.Default.Unregister(); } catch (Exception) { }
        }
    }
}
