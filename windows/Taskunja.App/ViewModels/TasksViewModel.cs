using System.Collections.ObjectModel;
using Taskunja.App.Services;
using Taskunja.Core;
using Taskunja.Core.Api;
using Taskunja.Core.Logic;

namespace Taskunja.App.ViewModels;

public enum ViewKind { Today, Upcoming, All, Favorites, Project, Label, Search, Calendar }

public sealed record ViewSpec(ViewKind Kind, long Id = 0, string Query = "");

/// <summary>Builds the grouped task list for the current view from the in-memory repository.</summary>
public sealed partial class TasksViewModel : Observable
{
    private readonly AppServices _app = AppServices.Instance;
    private readonly Dictionary<long, TaskRow> _rowCache = [];
    private readonly Dictionary<string, HeaderRow> _headerCache = [];

    private ObservableCollection<RowBase> _rows = [];
    /// <summary>Replaced as a whole when the view changes (one reset instead of hundreds of inserts).</summary>
    public ObservableCollection<RowBase> Rows { get => _rows; private set => Set(ref _rows, value); }
    private bool _replaceRows = true;

    /// <summary>Upcoming: show only this day (week strip selection).</summary>
    public DateOnly? DayFilter { get; set; }

    /// <summary>Saved filter results and done tasks per project, so revisiting a view is instant.</summary>
    private static readonly Dictionary<(long, bool), List<TaskItem>> RemoteCache = [];
    public ViewSpec Spec { get; private set; } = new(ViewKind.Today);

    private string _title = "";
    public string Title { get => _title; private set => Set(ref _title, value); }

    private string _subtitle = "";
    public string Subtitle { get => _subtitle; private set => Set(ref _subtitle, value); }

    private bool _isEmpty;
    public bool IsEmpty { get => _isEmpty; private set => Set(ref _isEmpty, value); }

    public ListSort Sort { get; set; } = ListSort.Due;
    public bool ShowDone { get; set; }

    /// <summary>Done tasks or saved-filter results loaded from the server.</summary>
    private List<TaskItem> _remote = [];
    private bool _remoteLoaded;

    public Project? CurrentProject => Spec.Kind == ViewKind.Project ? _app.Repo.GetProject(Spec.Id) : null;
    public bool IsSavedFilter => CurrentProject?.IsSavedFilter == true;

    public void Show(ViewSpec spec)
    {
        var changed = spec != Spec;
        Spec = spec;
        if (changed)
        {
            _remote = RemoteCache.GetValueOrDefault((spec.Id, true)) is { } cached && spec.Kind == ViewKind.Project ? cached : [];
            _remoteLoaded = false;
            ShowDone = false;
            DayFilter = null;
            _replaceRows = true;
        }
        Refresh();
        if (IsSavedFilter && !_remoteLoaded) _ = LoadRemoteAsync();
    }

    public async Task LoadRemoteAsync()
    {
        if (CurrentProject is not { } p || _app.Client() is not { } api) return;
        try
        {
            var viewId = p.ListViewId > 0 ? p.ListViewId : (await api.ProjectViewsAsync(p.Id)).FirstOrDefault(v => v.Kind == "list")?.Id ?? 0;
            if (viewId == 0) return;
            var json = await api.ViewTasksAsync(p.Id, viewId, p.IsSavedFilter ? null : "done = true");
            if (Spec.Kind != ViewKind.Project || Spec.Id != p.Id) return; // the user moved on
            _remote = json.EnumerateArray().Select(e => Mapping.ToTask(e)).ToList();
            _remoteLoaded = true;
            RemoteCache[(p.Id, p.IsSavedFilter)] = _remote;
        }
        catch (Exception) { _remote = []; }
        Refresh();
    }

    private TaskRow Row(TaskItem t, Dictionary<long, Project> projects, bool showProject)
    {
        projects.TryGetValue(t.ProjectId, out var project);
        if (_rowCache.TryGetValue(t.Id, out var row)) row.Update(t, project, showProject);
        else _rowCache[t.Id] = row = new TaskRow(t, project, showProject);
        return row;
    }

    private HeaderRow Header(string key, string text, bool overdue = false)
    {
        if (!_headerCache.TryGetValue(key, out var h) || h.Text != text)
            _headerCache[key] = h = new HeaderRow(key, text, overdue ? Palette.Brush(Palette.Overdue) : null);
        return h;
    }

    /// <summary>Rebuilds the visible rows (call on the UI thread).</summary>
    public void Refresh()
    {
        var all = _app.Repo.Tasks();
        var projects = _app.Repo.Projects().ToDictionary(p => p.Id);
        var rows = new List<RowBase>();
        var count = 0;

        void Section(string key, string? header, IEnumerable<TaskItem> tasks, bool showProject = true, bool overdue = false)
        {
            var list = tasks as IList<TaskItem> ?? tasks.ToList();
            if (list.Count == 0) return;
            if (header is not null) rows.Add(Header(key, header, overdue));
            foreach (var t in list) rows.Add(Row(t, projects, showProject));
            count += list.Count;
        }

        switch (Spec.Kind)
        {
            case ViewKind.Today:
            {
                Title = L.S("tab_today");
                var overdue = TaskFilters.Overdue(all);
                var today = TaskFilters.DueToday(all);
                Section("overdue", L.F("section_overdue", overdue.Count), overdue, overdue: true);
                Section("today", L.F("section_today", today.Count), today);
                Section("fav", L.S("section_favorites"), TaskFilters.Open(all).Where(t => t.IsFavorite && t.DueDate is null).ToList());
                Subtitle = L.LongDate(DateOnly.FromDateTime(DateTime.Now)) + " · " + L.Plural("today_summary", today.Count)
                    + (overdue.Count > 0 ? " · " + L.Plural("overdue_summary", overdue.Count) : "");
                break;
            }
            case ViewKind.Upcoming:
            {
                Title = L.S("tab_upcoming");
                var overdue = TaskFilters.Overdue(all);
                if (DayFilter is { } only)
                {
                    var list = TaskFilters.ByDay(all, 14).FirstOrDefault(d => d.Day == only).Tasks ?? new List<TaskItem>();
                    Section("d" + only.DayNumber, L.DayHeader(only), list);
                    Subtitle = L.DayHeader(only);
                    break;
                }
                Section("overdue", L.F("section_overdue", overdue.Count), overdue, overdue: true);
                foreach (var (day, tasks) in TaskFilters.ByDay(all, 14)) Section("d" + day.DayNumber, L.DayHeader(day), tasks);
                Section("later", L.S("section_later"), TaskFilters.Later(all, 14));
                Section("nodate", L.S("section_no_date"), TaskFilters.Open(all).Where(t => t.DueDate is null).OrderByDescending(t => t.Priority).ToList());
                Subtitle = L.S("list_next_7_days");
                break;
            }
            case ViewKind.All:
            {
                Title = L.S("list_all");
                var open = TaskFilters.Apply(new ListOptions(ListMode.All, IncludeNoDate: true, Sort: Sort), all);
                foreach (var g in open.GroupBy(t => t.ProjectId).OrderBy(g => projects.TryGetValue(g.Key, out var p) ? p.Position : double.MaxValue))
                    Section("p" + g.Key, projects.TryGetValue(g.Key, out var p) ? p.Title : "–", g.ToList(), showProject: false);
                Subtitle = L.Plural("today_summary", TaskFilters.DueToday(all).Count);
                break;
            }
            case ViewKind.Favorites:
                Title = L.S("list_favorites");
                Section("fav", null, TaskFilters.Apply(new ListOptions(ListMode.Favorites, IncludeNoDate: true, Sort: Sort), all));
                Subtitle = "";
                break;
            case ViewKind.Project when IsSavedFilter:
                Title = CurrentProject?.Title ?? "";
                Section("filter", null, _remote.Where(t => !t.Done).ToList());
                Subtitle = L.S("saved_filters");
                break;
            case ViewKind.Project:
            {
                var p = CurrentProject;
                Title = p?.Title ?? "";
                var open = TaskFilters.Apply(new ListOptions(ListMode.Project, ProjectId: Spec.Id, IncludeNoDate: true, Sort: Sort), all);
                Section("open", null, open, showProject: false);
                if (ShowDone)
                {
                    var local = all.Where(t => t.ProjectId == Spec.Id && t.Done).ToList();
                    var done = local.Concat(_remote.Where(r => local.All(l => l.Id != r.Id))).OrderByDescending(t => t.DoneAt).ToList();
                    Section("done", L.F("section_done", done.Count), done, showProject: false);
                }
                Subtitle = p?.Description is { Length: > 0 } d ? HtmlText.ToPlain(d) : "";
                break;
            }
            case ViewKind.Label:
            {
                var label = _app.Repo.Labels().FirstOrDefault(l => l.Id == Spec.Id);
                Title = label?.Title ?? L.S("labels");
                Section("label", null, TaskFilters.Apply(new ListOptions(ListMode.Label, LabelId: Spec.Id, IncludeNoDate: true, Sort: Sort), all));
                Subtitle = L.S("labels");
                break;
            }
            case ViewKind.Calendar:
                Title = L.S("win_calendar");
                Subtitle = L.S("win_calendar_hint");
                count = 1; // the calendar has its own (never empty) surface
                break;
            case ViewKind.Search:
                Title = L.S("tab_search");
                Section("search", null, TaskFilters.Search(all, Spec.Query));
                Subtitle = $"„{Spec.Query}“";
                break;
        }

        // Forget rows of tasks that no longer exist.
        var ids = all.Select(t => t.Id).ToHashSet();
        foreach (var stale in _rowCache.Keys.Where(k => !ids.Contains(k) && _remote.All(r => r.Id != k)).ToList()) _rowCache.Remove(stale);

        if (_replaceRows)
        {
            _replaceRows = false;
            Rows = new ObservableCollection<RowBase>(rows);
        }
        else CollectionSync.Apply(Rows, rows);
        IsEmpty = count == 0;
    }
}
