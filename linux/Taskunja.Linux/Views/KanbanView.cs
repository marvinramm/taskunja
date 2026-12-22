using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Taskunja.App.Controls;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;
using Taskunja.Core;
using Taskunja.Core.Api;

namespace Taskunja.App.Views;

/// <summary>
/// Kanban board of a project. The last board of every project is cached, so switching projects shows it
/// instantly while the server copy is loaded in the background. Cards can be dragged between columns.
/// </summary>
public sealed class KanbanView : UserControl
{
    private static readonly Dictionary<long, List<Bucket>> Cache = [];

    private readonly AppServices _app = AppServices.Instance;
    private readonly MainWindow _window;
    private readonly StackPanel _columns = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
    private readonly ScrollViewer _scroller;
    private readonly TextBlock _error = Ui.Wrapped("", "error");
    private readonly ProgressBar _busy = new ProgressBar { IsIndeterminate = true, Width = 80, MinWidth = 0, IsVisible = false }.Cls("thin");
    private Project? _project;
    private long _viewId;
    private List<Bucket> _buckets = [];
    private int _loadVersion;
    private string _signature = "";

    /// <summary>A card was clicked.</summary>
    public event Action<long>? TaskInvoked;

    internal IReadOnlyList<Bucket> Buckets => _buckets;

    public KanbanView(MainWindow window)
    {
        _window = window;
        _error.IsVisible = false;
        _columns.Margin = new Thickness(0, 0, 32, 16);
        _scroller = new ScrollViewer { Content = _columns, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"), RowSpacing = 8,
            Children = { Ui.Row(10, Ui.Text(L.S("win_drag_hint"), "caption"), _busy), _error.At(row: 1), _scroller.At(row: 2) },
        };
    }

    /// <summary>Forgets all boards (another account signs in).</summary>
    public static void ClearCache() => Cache.Clear();

    public async Task LoadAsync(Project project)
    {
        var switched = _project?.Id != project.Id;
        _project = project;
        var version = ++_loadVersion;
        _error.IsVisible = false;
        if (switched)
        {
            _buckets = Cache.GetValueOrDefault(project.Id) ?? [];
            _signature = "";
            _scroller.Offset = default;
            Render();
        }

        if (Program.Demo)
        {
            _buckets = DemoBuckets(project);
            Render();
            return;
        }
        if (_app.Client() is not { } api) return;
        _busy.IsVisible = true;
        try
        {
            _viewId = project.KanbanViewId > 0 ? project.KanbanViewId
                : (await api.ProjectViewsAsync(project.Id)).FirstOrDefault(v => v.Kind == "kanban")?.Id ?? 0;
            if (_viewId == 0)
            {
                ShowError(L.S("win_kanban_unavailable"));
                return;
            }
            var json = await api.ViewTasksAsync(project.Id, _viewId);
            var buckets = json.EnumerateArray()
                .Select(e => e.Deserialize(ApiJson.Default.BucketDto)!)
                .OrderBy(b => b.Position)
                .Select(b => new Bucket(b.Id, b.Title, b.Limit, b.Position, b.Tasks?.Select(t => Mapping.ToTask(t)).ToList() ?? []))
                .ToList();
            if (version != _loadVersion) return; // another project was opened meanwhile
            Cache[project.Id] = _buckets = buckets;
            Render();
        }
        catch (Exception ex)
        {
            if (version == _loadVersion) ShowError(ex is OfflineException ? L.S("win_kanban_offline") : AppServices.ErrorText(ex));
        }
        finally
        {
            if (version == _loadVersion) _busy.IsVisible = false;
        }
    }

    /// <summary>Applies local edits (title, dates, done, deletes) to the cards without a server round trip.</summary>
    public void RefreshFromRepo() => Render();

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }

    /// <summary>Local version of a card (edits made in the detail pane), or null if it was deleted.</summary>
    private TaskItem? Fresh(TaskItem t)
    {
        var local = _app.Repo.Get(t.Id);
        if (local is null) return t;
        return local.PendingDelete ? null : local with { BucketId = t.BucketId };
    }

    private void Render()
    {
        var columns = _buckets.Select(b => (Bucket: b, Tasks: b.Tasks.Select(Fresh).OfType<TaskItem>().ToList())).ToList();
        var signature = $"{_project?.Id}|{Palette.Dark}|" + string.Join(";", columns.Select(c => $"{c.Bucket.Id}:{c.Bucket.Title}:" + string.Join(",", c.Tasks.Select(t =>
            $"{t.Id}/{t.Title}/{t.DueDate?.ToUnixTimeSeconds()}/{t.Priority}/{t.Done}/{t.HexColor}/{t.PercentDone}/{t.IsFavorite}/{t.Reminders.Count}/{t.CommentCount}/{t.AttachmentCount}/{t.Description.Length}/{string.Join("+", t.Labels.Select(l => l.Title))}"))));
        if (signature == _signature) return;
        _signature = signature;

        _columns.Children.Clear();
        foreach (var (bucket, tasks) in columns) _columns.Children.Add(Column(bucket, tasks));
        if (_buckets.Count == 0) return;
        var add = new Button { VerticalAlignment = VerticalAlignment.Top, Content = Ui.Row(6, new Icon("add", 14), Ui.Text(L.S("new_bucket"))) };
        add.Click += (_, _) => NewBucketAsync().Fire();
        _columns.Children.Add(add);
    }

    private Border Column(Bucket bucket, List<TaskItem> tasks)
    {
        var list = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 8, 4) };
        foreach (var t in tasks) list.Children.Add(Card(t, bucket));

        var name = Ui.Text(bucket.Title, "strong");
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        var done = new Icon("checkmark_circle", 16) { IsVisible = _project is { DoneBucketId: > 0 } p && p.DoneBucketId == bucket.Id }.Cls("accent");
        var count = new TextBlock { Text = bucket.Limit > 0 ? $"{tasks.Count}/{bucket.Limit}" : tasks.Count.ToString(CultureInfo.CurrentCulture) };
        if (bucket.Limit > 0 && tasks.Count > bucket.Limit) count.Foreground = Palette.Brush(Palette.Overdue);
        var header = Ui.Columns("Auto,*,Auto", 6, done, name, new Border { Child = count }.Cls("badge"));
        header.Margin = new Thickness(2, 0, 6, 10);

        var column = new Border
        {
            Child = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { header, new ScrollViewer { Content = list }.At(row: 1) } },
        }.Cls("column");
        TaskDrag.Target(column, id => MoveAsync(id, bucket.Id).Fire());
        return column;
    }

    private Border Card(TaskItem t, Bucket bucket)
    {
        Control title = TaskRowView.TitleText(t, 3);
        if (Palette.Brush(t.HexColor) is { } color)
        {
            var dot = Ui.Dot(color);
            dot.VerticalAlignment = VerticalAlignment.Top;
            dot.Margin = new Thickness(0, 6, 0, 0);
            title = Ui.Columns("Auto,*", 7, dot, title);
        }
        var panel = Ui.Col(6, title);

        var meta = new WrapPanel { ItemSpacing = 10, LineSpacing = 3 };
        meta.Children.AddRange(TaskRowView.Meta(t));
        if (t.IsFavorite) meta.Children.Add(new Icon("star_filled", 13) { Foreground = Palette.Brush(Ui.StarColor) });
        if (meta.Children.Count > 0) panel.Children.Add(meta);
        if (t.Labels.Count > 0)
        {
            var labels = new WrapPanel { ItemSpacing = 6, LineSpacing = 4 };
            foreach (var l in t.Labels) labels.Children.Add(Ui.LabelChip(l.Title, l.HexColor));
            panel.Children.Add(labels);
        }
        if (t.PercentDone > 0 && !t.Done) panel.Children.Add(new ProgressBar { Value = t.PercentDone * 100, MinWidth = 0 }.Cls("thin"));

        var card = new Border { Child = panel, Tag = t.Id }.Cls("kcard");
        if (Palette.Priority(t.Priority) is { } pc)
        {
            card.BorderBrush = Palette.Brush(pc);
            card.BorderThickness = new Thickness(3, 1, 1, 1);
        }
        TaskDrag.Source(card, t.Id, () => TaskInvoked?.Invoke(t.Id));
        card.ContextFlyout = CardMenu(t, bucket);
        return card;
    }

    private MenuFlyout CardMenu(TaskItem t, Bucket current)
    {
        var menu = new MenuFlyout();
        menu.Items.Add(Ui.Item(L.S("win_open"), "open", () => TaskInvoked?.Invoke(t.Id)));
        if (!t.Done && t.Id > 0)
            menu.Items.Add(Ui.Item(L.S("action_done"), "checkmark", () =>
            {
                _app.Sounds.TaskDone();
                if (_project is { DoneBucketId: > 0 } p && p.DoneBucketId != current.Id) MoveAsync(t.Id, p.DoneBucketId).Fire();
                else _app.Repo.SetDone(t.Id, true);
            }));
        var targets = _buckets.Where(b => b.Id != current.Id).ToList();
        if (targets.Count > 0)
        {
            var move = new MenuItem { Header = L.S("move_to"), Icon = new Icon("board") };
            foreach (var b in targets) move.Items.Add(Ui.Item(b.Title, "chevron_right", () => MoveAsync(t.Id, b.Id).Fire()));
            menu.Items.Add(move);
        }
        return menu;
    }

    internal async Task MoveAsync(long taskId, long bucketId)
    {
        if (_project is not { } project) return;
        var source = _buckets.FirstOrDefault(b => b.Tasks.Any(t => t.Id == taskId));
        if (source is null || source.Id == bucketId) return;

        // Optimistic: move the card right away, then tell the server.
        var task = source.Tasks.First(t => t.Id == taskId);
        _buckets = _buckets.Select(b =>
            b.Id == source.Id ? b with { Tasks = b.Tasks.Where(t => t.Id != taskId).ToList() }
            : b.Id == bucketId ? b with { Tasks = [.. b.Tasks, task with { BucketId = bucketId }] }
            : b).ToList();
        Cache[project.Id] = _buckets;
        Render();

        if (Program.Demo || _app.Client() is not { } api) return;
        _busy.IsVisible = true;
        string? error = null;
        try
        {
            await api.MoveToBucketAsync(project.Id, _viewId, bucketId, taskId);
            // Moving into the done column marks the task done on the server: refresh the local copy.
            try { _app.Repo.ApplyServerTask(Mapping.ToTask(await api.TaskAsync(taskId))); } catch (Exception) { }
        }
        catch (Exception ex) { error = AppServices.ErrorText(ex); }
        finally { _busy.IsVisible = false; }
        if (_project?.Id != project.Id) return;
        await LoadAsync(project);
        if (error is not null) ShowError(error); // after loading, which clears the message
    }

    private async Task NewBucketAsync()
    {
        if (_project is not { } project || _app.Client() is not { } api) return;
        var box = new TextBox();
        if (await _window.Dialogs.PromptAsync(L.S("new_bucket"), Ui.Field(L.S("title"), box), box, L.S("create")) is not { } title) return;
        try
        {
            await api.CreateBucketAsync(project.Id, _viewId, title);
            await LoadAsync(project);
        }
        catch (Exception ex) { ShowError(AppServices.ErrorText(ex)); }
    }

    /// <summary>Sample board for <c>--demo</c> (no server).</summary>
    private List<Bucket> DemoBuckets(Project project)
    {
        if (Cache.TryGetValue(project.Id, out var cached)) return cached;
        var tasks = _app.Repo.Tasks().Where(t => t.ProjectId == project.Id && !t.Done).OrderBy(t => t.Id).ToList();
        return Cache[project.Id] =
        [
            new(-1, "To do", 0, 1, tasks.Where((_, i) => i % 3 == 0).ToList()),
            new(-2, "In progress", 3, 2, tasks.Where((_, i) => i % 3 == 1).ToList()),
            new(-3, "Review", 0, 3, tasks.Where((_, i) => i % 3 == 2).ToList()),
            new(-4, "Done", 0, 4, []),
        ];
    }
}
