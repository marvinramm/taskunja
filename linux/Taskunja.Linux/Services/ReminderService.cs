using Taskunja.Core;
using Taskunja.Core.Logic;

namespace Taskunja.App.Services;

/// <summary>Shows notifications for reminders and due dates.</summary>
public sealed class ReminderService(AppServices app) : IDisposable
{
    /// <summary>
    /// Linux timers stand still while the computer sleeps. Checking at least this often keeps a reminder
    /// from being late by the time slept; nothing runs in between.
    /// </summary>
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(30);

    private readonly Notifier _notifier = new();
    private readonly HashSet<string> _shown = [];
    private readonly Lock _lock = new();
    private DateTimeOffset _lastCheck = DateTimeOffset.Now.AddMinutes(-1);
    private Timer? _timer;

    /// <summary>Invoked on a background thread when a notification button or body is clicked.</summary>
    public event Action<string, long>? Invoked;

    public void Start()
    {
        _timer = new Timer(_ => Tick(), null, Timeout.Infinite, Timeout.Infinite);
        app.Repo.Changed += Reschedule;
        Reschedule();
    }

    internal void Handle(string action, long taskId)
    {
        var id = app.Repo.Resolve(taskId);
        switch (action)
        {
            case "done": app.Repo.SetDone(id, true); break;
            case "snooze15": app.Repo.Snooze(id, 15); break;
            case "snooze60": app.Repo.Snooze(id, 60); break;
            case "update": _ = app.Updates.InstallAsync(); break;
            case "default": action = "open"; break;
        }
        Invoked?.Invoke(action, id);
    }

    internal IEnumerable<(TaskItem Task, DateTimeOffset At)> Upcoming()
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
        var wait = next is null ? Timeout.InfiniteTimeSpan : next.Value - now < MaxWait ? next.Value - now : MaxWait;
        try { _timer?.Change(wait, Timeout.InfiniteTimeSpan); } catch (ObjectDisposedException) { }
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
        var subtitle = task.DueDate is { } d ? L.F("due_at", L.Friendly(d)) : "";
        var desc = HtmlText.ToPlain(task.Description);
        if (desc.Length > 120) desc = desc[..120] + "…";
        _ = _notifier.ShowAsync(task.Title, string.Join("\n", new[] { subtitle, desc }.Where(x => x.Length > 0)),
        [
            ("default", L.S("win_open")), ("done", L.S("action_done")),
            ("snooze15", L.S("action_snooze_15")), ("snooze60", L.S("action_snooze_60")),
        ], action => Handle(action, task.Id), sticky: true);
    }

    public void ShowInfo(string text) => _ = _notifier.ShowAsync("Taskunja", text, [], _ => { }, sticky: false);

    public Task<bool> ShowUpdateAsync(string text, string button) =>
        _notifier.ShowAsync(L.S("update_available_title"), text, [("default", button), ("update", button)], _ => Handle("update", 0), sticky: false);

    public void Dispose()
    {
        app.Repo.Changed -= Reschedule;
        _timer?.Dispose();
        _notifier.Dispose();
    }
}
