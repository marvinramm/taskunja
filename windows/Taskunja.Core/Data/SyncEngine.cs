using System.Net;
using Taskunja.Core.Api;

namespace Taskunja.Core.Data;

/// <summary>Two-way sync: push local changes (last write wins), then pull projects, labels and open tasks.</summary>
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
            await PushAsync(api, ct).ConfigureAwait(false);
            await PullAsync(api, ct).ConfigureAwait(false);
            return null;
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

    private async Task PushAsync(VikunjaClient api, CancellationToken ct)
    {
        var labelCache = new Dictionary<string, LabelRef>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var task in repo.Pending())
        {
            if (task.PendingDelete)
            {
                if (task.Id > 0)
                {
                    try { await api.DeleteTaskAsync(task.Id, ct).ConfigureAwait(false); }
                    catch (ApiException e) when (e.Status is HttpStatusCode.NotFound or HttpStatusCode.Forbidden) { }
                }
                repo.Remove(task.Id);
            }
            else if (task.IsLocalOnly)
            {
                var json = await api.CreateTaskAsync(task.ProjectId, Mapping.ToJson(task, null), ct).ConfigureAwait(false);
                var created = Mapping.ToTask(json, task.SyncStamp);
                var labels = await ResolveLabelsAsync(api, task.Labels, labelCache, ct).ConfigureAwait(false);
                if (labels.Count > 0) await api.SetTaskLabelsAsync(created.Id, labels, ct).ConfigureAwait(false);
                repo.ReplaceCreated(task, created with { Labels = labels });
            }
            else
            {
                var current = task;
                if (task.Dirty)
                {
                    var baseJson = Mapping.BaseJson(task);
                    if (baseJson is null)
                    {
                        var fresh = await api.TaskAsync(task.Id, ct).ConfigureAwait(false);
                        baseJson = Mapping.BaseJson(Mapping.ToTask(fresh));
                    }
                    try
                    {
                        var json = await api.UpdateTaskAsync(task.Id, Mapping.ToJson(task, baseJson), ct).ConfigureAwait(false);
                        current = Mapping.ToTask(json, task.SyncStamp) with { Labels = task.Labels, LabelsDirty = task.LabelsDirty };
                    }
                    catch (ApiException e) when (e.Status == HttpStatusCode.NotFound)
                    {
                        repo.Remove(task.Id);
                        continue;
                    }
                }
                if (task.LabelsDirty)
                {
                    var labels = await ResolveLabelsAsync(api, task.Labels, labelCache, ct).ConfigureAwait(false);
                    await api.SetTaskLabelsAsync(task.Id, labels, ct).ConfigureAwait(false);
                    current = current with { Labels = labels };
                }
                repo.ApplyPushed(task, current with { Dirty = false, LabelsDirty = false });
            }
        }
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

    private async Task PullAsync(VikunjaClient api, CancellationToken ct)
    {
        var stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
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
