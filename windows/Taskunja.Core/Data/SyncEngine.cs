using System.Net;
using System.Text.Json;
using Taskunja.Core.Api;
using Taskunja.Core.Logic;

namespace Taskunja.Core.Data;

/// <summary>
/// The server refused some changes. Everything else was synced; the refused ones stay stored and are tried again.
/// </summary>
public sealed class RejectedException(int count, string taskTitle, string message) : Exception(message)
{
    public int Count { get; } = count;
    /// <summary>The first task that was refused; <see cref="Exception.Message"/> has the reason.</summary>
    public string TaskTitle { get; } = taskTitle;
}

/// <summary>
/// Two-way sync: push local changes (field by field, the last write wins), then pull projects, labels and open tasks.
/// </summary>
public sealed class SyncEngine(TaskRepository repo, Func<VikunjaClient?> client)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public bool IsRunning { get; private set; }
    public event Action<bool>? RunningChanged;

    /// <summary>Default project reported by the server for the user (set after the first sync).</summary>
    public long ServerDefaultProjectId { get; private set; }

    /// <returns>null on success, otherwise the error.</returns>
    public async Task<Exception?> SyncAsync(CancellationToken ct = default)
    {
        if (client() is not { } api) return new InvalidOperationException("Not signed in");
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        IsRunning = true;
        RunningChanged?.Invoke(true);
        try
        {
            var rejected = await PushAsync(api, ct).ConfigureAwait(false);
            await PullAsync(api, ct).ConfigureAwait(false);
            return rejected;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return e;
        }
        finally
        {
            IsRunning = false;
            _gate.Release();
            RunningChanged?.Invoke(false);
            repo.NotifyChanged();
        }
    }

    /// <summary>Sends all local changes. What the server refuses stays stored and is reported at the end.</summary>
    private async Task<RejectedException?> PushAsync(VikunjaClient api, CancellationToken ct)
    {
        var labelCache = new Dictionary<string, LabelRef>(StringComparer.CurrentCultureIgnoreCase);
        var rejected = 0;
        string title = "", message = "";
        foreach (var task in repo.Pending())
        {
            try { await PushTaskAsync(api, task, labelCache, ct).ConfigureAwait(false); }
            catch (ApiException e) when (IsRejection(e.Status))
            {
                if (rejected++ == 0) (title, message) = (task.Title, e.Message);
            }
        }
        return rejected == 0 ? null : new RejectedException(rejected, title, message);
    }

    /// <summary>True if the server refuses this one change, false if it would refuse every request at the moment.</summary>
    private static bool IsRejection(HttpStatusCode s) =>
        s == HttpStatusCode.InternalServerError
        || ((int)s is >= 400 and < 500 && s is not (HttpStatusCode.Unauthorized or HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests));

    private async Task PushTaskAsync(VikunjaClient api, TaskItem task, Dictionary<string, LabelRef> labelCache, CancellationToken ct)
    {
        if (task.PendingDelete)
        {
            if (task.Id > 0)
            {
                try { await api.DeleteTaskAsync(task.Id, ct).ConfigureAwait(false); }
                catch (ApiException e) when (e.Status is HttpStatusCode.NotFound or HttpStatusCode.Forbidden) { }
            }
            repo.Remove(task.Id);
            return;
        }

        if (task.IsLocalOnly)
        {
            var json = await api.CreateTaskAsync(task.ProjectId, Mapping.ToJson(task, null), ct).ConfigureAwait(false);
            // Store the server id first: if the labels fail, the task must not be created again.
            task = repo.ReplaceCreated(task, Mapping.ToTask(json, task.SyncStamp) with { Labels = task.Labels, LabelsDirty = task.Labels.Count > 0 });
            if (!task.LabelsDirty || task.Dirty) return;
        }

        JsonElement fresh;
        try { fresh = await api.TaskAsync(task.Id, ct).ConfigureAwait(false); }
        catch (ApiException e) when (e.Status == HttpStatusCode.NotFound)
        {
            repo.Remove(task.Id); // deleted on another device
            return;
        }
        catch (ApiException e) when (e.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden && task.Raw is not null)
        {
            // API tokens may lack the permission to read single tasks: use the version of the last sync.
            fresh = JsonSerializer.Deserialize(task.Raw, ApiJson.Default.JsonElement);
        }

        // Send only what changed here, on top of the current server version.
        var remote = Mapping.ToTask(fresh, task.SyncStamp);
        var merged = Mapping.ServerVersion(task) is { } known
            ? TaskMerge.Apply(known, task, remote)
            : task with { Raw = remote.Raw, Dirty = false, LabelsDirty = false, Labels = task.LabelsDirty ? task.Labels : remote.Labels };
        var current = remote;
        if (!(merged with { Labels = remote.Labels }).Equals(remote))
        {
            var json = await api.UpdateTaskAsync(task.Id, Mapping.ToJson(merged, Mapping.BaseJson(remote)), ct).ConfigureAwait(false);
            current = Mapping.WithServerLabels(Mapping.ToTask(json, task.SyncStamp), remote.Labels);
        }
        if (!merged.Labels.SequenceEqual(remote.Labels))
        {
            var labels = await ResolveLabelsAsync(api, merged.Labels, labelCache, ct).ConfigureAwait(false);
            await api.SetTaskLabelsAsync(task.Id, labels, ct).ConfigureAwait(false);
            current = Mapping.WithServerLabels(current, labels);
        }
        repo.ApplyPushed(task, current);
    }

    /// <summary>Labels with id 0 were typed in Quick Add and do not exist yet: create them.</summary>
    private async Task<List<LabelRef>> ResolveLabelsAsync(VikunjaClient api, IReadOnlyList<LabelRef> labels, Dictionary<string, LabelRef> cache, CancellationToken ct)
    {
        var result = new List<LabelRef>();
        foreach (var l in labels)
        {
            if (l.Id > 0) { result.Add(l); continue; }
            if (!cache.TryGetValue(l.Title, out var resolved))
            {
                var existing = repo.Labels().FirstOrDefault(x => x.Title.Equals(l.Title, StringComparison.CurrentCultureIgnoreCase));
                if (existing is not null) resolved = new LabelRef(existing.Id, existing.Title, existing.HexColor);
                else
                {
                    var created = await api.CreateLabelAsync(l.Title, ct: ct).ConfigureAwait(false);
                    resolved = new LabelRef(created.Id, created.Title, created.HexColor.TrimStart('#'));
                    repo.AddLabel(Mapping.ToLabel(created));
                }
                cache[l.Title] = resolved;
            }
            result.Add(resolved);
        }
        return result.DistinctBy(x => x.Id).ToList();
    }

    /// <summary>Marks what the latest pull has seen; must differ even between two syncs in the same millisecond.</summary>
    private long _lastStamp;

    private async Task PullAsync(VikunjaClient api, CancellationToken ct)
    {
        var stamp = _lastStamp = Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), _lastStamp + 1);
        var projectsTask = api.ProjectsAsync(ct);
        var labelsTask = api.LabelsAsync(ct);
        var tasksTask = api.TasksAsync("done = false", ct);
        await Task.WhenAll(projectsTask, labelsTask, tasksTask).ConfigureAwait(false);

        var projects = projectsTask.Result.Where(p => p.Id != -1).Select(Mapping.ToProject).ToList();
        var labels = labelsTask.Result.Select(Mapping.ToLabel).ToList();
        var tasks = tasksTask.Result.Select(e => Mapping.ToTask(e, stamp)).ToList();
        repo.ApplyPull(projects, labels, tasks, stamp);

        if (ServerDefaultProjectId == 0)
        {
            try { ServerDefaultProjectId = (await api.UserAsync(ct).ConfigureAwait(false)).Settings?.DefaultProjectId ?? 0; }
            catch (Exception) { /* optional */ }
        }
    }
}
