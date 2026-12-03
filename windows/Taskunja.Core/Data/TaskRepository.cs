using System.Collections.Concurrent;
using Taskunja.Core.Logic;

namespace Taskunja.Core.Data;

/// <summary>
/// Single source of truth for the UI. All data is held in memory (fast reads, no I/O on the UI thread)
/// and written through to SQLite. Local changes are marked dirty and pushed by <see cref="SyncEngine"/>.
/// </summary>
public sealed class TaskRepository(Store store)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<long, TaskItem> _tasks = [];
    private List<Project> _projects = [];
    private List<Label> _labels = [];
    private readonly ConcurrentDictionary<long, long> _idRemap = new();
    private long _lastTempId;

    /// <summary>Raised (on a background thread) after any data change.</summary>
    public event Action? Changed;

    /// <summary>Raised after a local edit; used to schedule a sync.</summary>
    public event Action? LocalChanged;

    public Func<int> DefaultHour { get; set; } = () => 12;
    public Func<long> DefaultProjectId { get; set; } = () => 0;

    public void Load()
    {
        var tasks = store.LoadTasks();
        var projects = store.LoadProjects();
        var labels = store.LoadLabels();
        lock (_lock)
        {
            _tasks.Clear();
            foreach (var t in tasks) _tasks[t.Id] = t;
            _projects = projects;
            _labels = labels;
        }
        Changed?.Invoke();
    }

    // ---- reads ---------------------------------------------------------------------------

    public List<TaskItem> Tasks() { lock (_lock) return [.. _tasks.Values]; }
    public List<Project> Projects() { lock (_lock) return [.. _projects]; }
    public List<Label> Labels() { lock (_lock) return [.. _labels]; }
    public TaskItem? Get(long id) { lock (_lock) return _tasks.GetValueOrDefault(id); }
    public Project? GetProject(long id) { lock (_lock) return _projects.FirstOrDefault(p => p.Id == id); }
    public int PendingCount() { lock (_lock) return _tasks.Values.Count(t => t.Dirty || t.LabelsDirty || t.PendingDelete); }

    /// <summary>Follows ids of tasks that were created offline and received a server id.</summary>
    public long Resolve(long id) => _idRemap.TryGetValue(id, out var mapped) ? mapped : id;

    // ---- local mutations -----------------------------------------------------------------

    private void Save(TaskItem task, bool labelsChanged = false)
    {
        var t = task with { Dirty = true, LabelsDirty = task.LabelsDirty || labelsChanged };
        lock (_lock) _tasks[t.Id] = t;
        store.UpsertTask(t);
        Changed?.Invoke();
        LocalChanged?.Invoke();
    }

    public long Create(TaskItem task)
    {
        var id = -Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Interlocked.Increment(ref _lastTempId));
        _lastTempId = -id;
        Save(task with { Id = id, Created = DateTimeOffset.Now }, labelsChanged: task.Labels.Count > 0);
        return id;
    }

    /// <summary>Creates a task from Quick Add Magic text and returns its (temporary) id.</summary>
    public long QuickAdd(string input, long fallbackProjectId = 0)
    {
        var parsed = QuickAddParser.Parse(input, defaultTime: new TimeOnly(DefaultHour(), 0));
        List<Project> projects;
        List<Label> labels;
        lock (_lock)
        {
            projects = _projects.Where(p => p.Id > 0).ToList();
            labels = [.. _labels];
        }
        var projectId = (parsed.Project is { } name ? projects.FirstOrDefault(p => p.Title.Equals(name, StringComparison.CurrentCultureIgnoreCase))?.Id : null)
            ?? (fallbackProjectId > 0 ? fallbackProjectId : (long?)null)
            ?? (projects.Any(p => p.Id == DefaultProjectId()) ? DefaultProjectId() : (long?)null)
            ?? projects.FirstOrDefault()?.Id
            ?? throw new InvalidOperationException("No project available");
        var labelRefs = (parsed.Labels ?? []).Select(n =>
            labels.FirstOrDefault(l => l.Title.Equals(n, StringComparison.CurrentCultureIgnoreCase)) is { } l
                ? new LabelRef(l.Id, l.Title, l.HexColor)
                : new LabelRef(0, n)).ToList();
        return Create(new TaskItem
        {
            ProjectId = projectId,
            Title = string.IsNullOrWhiteSpace(parsed.Title) ? input.Trim() : parsed.Title,
            DueDate = parsed.DueDate is { } d ? new DateTimeOffset(DateTime.SpecifyKind(d, DateTimeKind.Local)) : null,
            Priority = parsed.Priority,
            RepeatAfter = parsed.RepeatAfterSeconds,
            RepeatMode = parsed.RepeatMode,
            Labels = labelRefs,
        });
    }

    public void Update(TaskItem task)
    {
        var old = Get(task.Id);
        Save(task, labelsChanged: old is not null && !old.Labels.SequenceEqual(task.Labels));
    }

    public void SetDone(long id, bool done)
    {
        if (Get(id) is not { } t) return;
        Save(t with { Done = done, DoneAt = done ? DateTimeOffset.Now : null });
    }

    public void ToggleFavorite(long id)
    {
        if (Get(id) is { } t) Save(t with { IsFavorite = !t.IsFavorite });
    }

    /// <summary>Moves the due date to <paramref name="day"/>, keeping the time of day.</summary>
    public void Reschedule(long id, DateOnly? day)
    {
        if (Get(id) is not { } t) return;
        if (day is null) { Save(t with { DueDate = null }); return; }
        var time = t.DueDate is { } due ? TimeOnly.FromDateTime(due.LocalDateTime) : new TimeOnly(DefaultHour(), 0);
        Save(t with { DueDate = new DateTimeOffset(day.Value.ToDateTime(time, DateTimeKind.Local)) });
    }

    public void Snooze(long id, int minutes)
    {
        if (Get(id) is not { } t) return;
        var now = DateTimeOffset.Now;
        var reminders = t.Reminders.Where(r => r.RelativeTo is not null || r.Absolute > now).ToList();
        reminders.Add(new Reminder(Absolute: now.AddMinutes(minutes)));
        Save(t with { Reminders = reminders });
    }

    public void Delete(long id)
    {
        if (Get(id) is not { } t) return;
        if (t.IsLocalOnly)
        {
            lock (_lock) _tasks.Remove(id);
            store.DeleteTask(id);
            Changed?.Invoke();
        }
        else Save(t with { PendingDelete = true });
    }

    public void Restore(TaskItem task) => Save(task with { PendingDelete = false });

    // ---- used by the sync engine ---------------------------------------------------------

    internal List<TaskItem> Pending()
    {
        lock (_lock) return _tasks.Values.Where(t => t.Dirty || t.LabelsDirty || t.PendingDelete).OrderByDescending(t => t.Id).ToList();
    }

    /// <summary>Stores a server version unless the task was edited again in the meantime.</summary>
    internal void ApplyPushed(TaskItem before, TaskItem after)
    {
        lock (_lock)
        {
            if (_tasks.TryGetValue(before.Id, out var latest) && !latest.Equals(before)) return;
            _tasks[after.Id] = after;
        }
        store.UpsertTask(after);
    }

    internal void ReplaceCreated(TaskItem local, TaskItem created)
    {
        TaskItem result;
        lock (_lock)
        {
            var latest = _tasks.GetValueOrDefault(local.Id);
            result = latest is not null && !latest.Equals(local)
                // Edited while the create request was running: keep edits, push them next round.
                ? latest with { Id = created.Id, Raw = created.Raw, Identifier = created.Identifier, Index = created.Index }
                : created;
            _tasks.Remove(local.Id);
            _tasks[result.Id] = result;
        }
        _idRemap[local.Id] = created.Id;
        store.DeleteTask(local.Id);
        store.UpsertTask(result);
    }

    internal void Remove(long id)
    {
        lock (_lock) _tasks.Remove(id);
        store.DeleteTask(id);
    }

    internal void ApplyPull(List<Project> projects, List<Label> labels, List<TaskItem> openTasks, long stamp)
    {
        lock (_lock)
        {
            _projects = projects;
            _labels = labels;
            var pendingIds = _tasks.Values.Where(t => t.Dirty || t.LabelsDirty || t.PendingDelete).Select(t => t.Id).ToHashSet();
            var fresh = openTasks.Where(t => !pendingIds.Contains(t.Id)).Select(t => t with { SyncStamp = stamp }).ToList();
            foreach (var t in fresh) _tasks[t.Id] = t;
            foreach (var stale in _tasks.Values.Where(t => t.Id > 0 && t.SyncStamp != stamp && !pendingIds.Contains(t.Id)).Select(t => t.Id).ToList())
                _tasks.Remove(stale);
            store.ReplaceProjects(projects);
            store.ReplaceLabels(labels);
            store.UpsertTasks(fresh);
            store.DeleteStaleTasks(stamp);
        }
        Changed?.Invoke();
    }

    /// <summary>Stores a single task fetched from the server (e.g. when opening details).</summary>
    public void ApplyServerTask(TaskItem task)
    {
        lock (_lock)
        {
            if (_tasks.TryGetValue(task.Id, out var local) && local.HasPendingChanges) return;
            _tasks[task.Id] = task with { SyncStamp = local?.SyncStamp ?? 0 };
        }
        store.UpsertTask(task);
        Changed?.Invoke();
    }

    public void AddProject(Project p)
    {
        lock (_lock) { _projects.RemoveAll(x => x.Id == p.Id); _projects.Add(p); }
        store.AddProject(p);
        Changed?.Invoke();
    }

    /// <summary>All subprojects (any depth) of <paramref name="projectId"/>.</summary>
    public HashSet<long> DescendantIds(long projectId)
    {
        var all = Projects();
        var result = new HashSet<long>();
        var queue = new Queue<long>([projectId]);
        while (queue.TryDequeue(out var parent))
            foreach (var child in all.Where(p => p.ParentId == parent && result.Add(p.Id))) queue.Enqueue(child.Id);
        return result;
    }

    /// <summary>
    /// Removes a project, its subprojects and all their tasks locally – after it was deleted or archived on the server
    /// (archived projects are not synced, so they would disappear with the next pull anyway).
    /// </summary>
    public void RemoveProjectTree(long projectId)
    {
        var ids = DescendantIds(projectId);
        ids.Add(projectId);
        List<long> removedTasks;
        lock (_lock)
        {
            _projects = _projects.Where(p => !ids.Contains(p.Id)).ToList();
            removedTasks = _tasks.Values.Where(t => ids.Contains(t.ProjectId)).Select(t => t.Id).ToList();
            foreach (var id in removedTasks) _tasks.Remove(id);
            store.ReplaceProjects(_projects);
        }
        foreach (var id in removedTasks) store.DeleteTask(id);
        Changed?.Invoke();
    }

    public void AddLabel(Label l)
    {
        lock (_lock) { _labels.RemoveAll(x => x.Id == l.Id); _labels.Add(l); }
        store.ReplaceLabels(Labels());
        Changed?.Invoke();
    }

    public void NotifyChanged() => Changed?.Invoke();

    public void ClearAll()
    {
        lock (_lock) { _tasks.Clear(); _projects = []; _labels = []; }
        store.ClearAll();
        Changed?.Invoke();
    }
}
