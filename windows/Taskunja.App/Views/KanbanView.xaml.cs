using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;
using Taskunja.Core;
using Taskunja.Core.Logic;
using Taskunja.Core.Api;
using Windows.ApplicationModel.DataTransfer;

namespace Taskunja.App.Views;

/// <summary>
/// Kanban board of a project. The last board of every project is cached, so switching projects shows it
/// instantly while the server copy is loaded in the background. Cards can be dragged between columns.
/// </summary>
public sealed partial class KanbanView : UserControl
{
    private static readonly Dictionary<long, List<Bucket>> Cache = [];

    private readonly AppServices _app = AppServices.Instance;
    private Project? _project;
    private long _viewId;
    private List<Bucket> _buckets = [];
    private int _loadVersion;
    private string _signature = "";

    /// <summary>A card was clicked.</summary>
    public event Action<long>? TaskInvoked;

    public KanbanView()
    {
        InitializeComponent();
    }

    public async Task LoadAsync(Project project)
    {
        var switched = _project?.Id != project.Id;
        _project = project;
        var version = ++_loadVersion;
        ErrorBar.IsOpen = false;
        if (switched)
        {
            _buckets = Cache.GetValueOrDefault(project.Id) ?? [];
            _signature = "";
            Scroller.ChangeView(0, null, null, disableAnimation: true);
            Render();
        }

        if (Program.Demo)
        {
            _buckets = DemoBuckets(project);
            Render();
            return;
        }
        if (_app.Client() is not { } api) return;
        Busy.IsActive = true;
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
            if (version == _loadVersion) Busy.IsActive = false;
        }
    }

    /// <summary>Applies local edits (title, dates, done, deletes) to the cards without a server round trip.</summary>
    public void RefreshFromRepo() => Render();

    private void ShowError(string message)
    {
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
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
        var signature = (_project?.Id ?? 0) + "|" + Palette.Dark + "|" + string.Join(";", columns.Select(c =>
            $"{c.Bucket.Id}:{c.Bucket.Title}:" + string.Join(",", c.Tasks.Select(t => $"{t.Id}/{t.Title.GetHashCode()}/{t.DueDate?.ToUnixTimeSeconds()}/{t.Priority}/{t.Done}/{t.Labels.Count}"))));
        if (signature == _signature) return;
        _signature = signature;

        Columns.Children.Clear();
        foreach (var (bucket, tasks) in columns) Columns.Children.Add(Column(bucket, tasks));
        if (_buckets.Count == 0) return;

        var add = new Button
        {
            VerticalAlignment = VerticalAlignment.Top,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { new FontIcon { Glyph = "", FontSize = 12 }, new TextBlock { Text = L.S("new_bucket") } } },
        };
        add.Click += async (_, _) => await NewBucketAsync();
        Columns.Children.Add(add);
    }

    private Border Column(Bucket bucket, List<TaskItem> tasks)
    {
        var list = new StackPanel { Spacing = 8, Padding = new Thickness(0, 0, 4, 4) };
        foreach (var t in tasks) list.Children.Add(Card(t, bucket));

        var header = new Grid { Margin = new Thickness(2, 0, 0, 10), ColumnSpacing = 8 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (_project is { DoneBucketId: > 0 } p && p.DoneBucketId == bucket.Id)
            title.Children.Add(new FontIcon { Glyph = "", FontSize = 13, Foreground = Palette.Accent });
        title.Children.Add(new TextBlock { Text = bucket.Title, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], TextTrimming = TextTrimming.CharacterEllipsis });
        header.Children.Add(title);
        var overLimit = bucket.Limit > 0 && tasks.Count > bucket.Limit;
        var count = new Border
        {
            Style = (Style)Resources["CountStyle"],
            Child = new TextBlock
            {
                Text = bucket.Limit > 0 ? $"{tasks.Count}/{bucket.Limit}" : tasks.Count.ToString(CultureInfo.CurrentCulture),
                FontSize = 12,
                Foreground = overLimit ? Palette.Brush(Palette.Overdue) : Palette.Secondary,
            },
        };
        Grid.SetColumn(count, 2);
        header.Children.Add(count);

        var scroller = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollMode = ScrollMode.Disabled };
        var content = new Grid();
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        content.Children.Add(header);
        Grid.SetRow(scroller, 1);
        content.Children.Add(scroller);

        var style = (Style)Resources["ColumnStyle"];
        var column = new Border { Style = style, Child = content, AllowDrop = true, Tag = bucket.Id };
        column.DragEnter += (_, e) =>
        {
            e.AcceptedOperation = DataPackageOperation.Move;
            if (e.DragUIOverride is { } ui) { ui.Caption = bucket.Title; ui.IsGlyphVisible = false; }
            column.Style = (Style)Resources["DropColumnStyle"];
        };
        column.DragOver += (_, e) => e.AcceptedOperation = DataPackageOperation.Move;
        column.DragLeave += (_, _) => column.Style = style;
        column.Drop += async (_, e) =>
        {
            column.Style = style;
            if (!e.DataView.Contains(StandardDataFormats.Text)) return;
            var text = await e.DataView.GetTextAsync();
            if (long.TryParse(text, out var taskId)) await MoveAsync(taskId, bucket.Id);
        };
        return column;
    }

    private Border Card(TaskItem t, Bucket bucket)
    {
        var panel = new StackPanel { Spacing = 6 };
        var titleRow = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() } };
        // Task color as a dot in front of the title.
        if (Palette.Brush(t.HexColor) is { } taskColor)
            titleRow.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 9, Height = 9, Fill = taskColor, Margin = new Thickness(0, 6, 7, 0), VerticalAlignment = VerticalAlignment.Top });
        var titleText = new TextBlock
        {
            Text = t.Title,
            TextWrapping = TextWrapping.Wrap,
            MaxLines = 3,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Opacity = t.Done ? 0.6 : 1,
            TextDecorations = t.Done ? Windows.UI.Text.TextDecorations.Strikethrough : Windows.UI.Text.TextDecorations.None,
            FontWeight = t.Priority >= 3 ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
        };
        Grid.SetColumn(titleText, 1);
        titleRow.Children.Add(titleText);
        panel.Children.Add(titleRow);

        var meta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        if (t.DueDate is { } d)
        {
            var overdue = !t.Done && d < DateTimeOffset.Now;
            var brush = overdue ? Palette.Brush(Palette.Overdue) : Palette.Secondary;
            meta.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 4,
                Children =
                {
                    new FontIcon { Glyph = "", FontSize = 11, Foreground = brush },
                    new TextBlock { Text = L.Friendly(d), FontSize = 12, Foreground = brush },
                },
            });
        }
        if (HtmlText.HasText(t.Description)) meta.Children.Add(new FontIcon { Glyph = "\uE8E4", FontSize = 11, Foreground = Palette.Secondary });
        if (t.IsRepeating) meta.Children.Add(new FontIcon { Glyph = "", FontSize = 11, Foreground = Palette.Secondary });
        if (t.CommentCount > 0) meta.Children.Add(Counter("", t.CommentCount));
        if (t.AttachmentCount > 0) meta.Children.Add(Counter("", t.AttachmentCount));
        if (t.IsFavorite) meta.Children.Add(new FontIcon { Glyph = "", FontSize = 11, Foreground = Palette.Brush(Windows.UI.Color.FromArgb(255, 0xFF, 0xB3, 0x00)) });
        if (meta.Children.Count > 0) panel.Children.Add(meta);

        if (t.Labels.Count > 0)
        {
            var labels = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            foreach (var l in t.Labels.Take(4))
                labels.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 0, 6, 1),
                    Background = Palette.Brush((Palette.Parse(l.HexColor) ?? Windows.UI.Color.FromArgb(255, 0x60, 0x60, 0x70)) with { A = 40 }),
                    Child = new TextBlock { Text = l.Title, FontSize = 11, Foreground = Palette.Brush(l.HexColor) ?? Palette.Secondary },
                });
            panel.Children.Add(labels);
        }
        if (t.PercentDone > 0 && !t.Done) panel.Children.Add(new ProgressBar { Value = t.PercentDone * 100, Margin = new Thickness(0, 2, 0, 0) });

        var card = new Border { Style = (Style)Resources["CardStyle"], Child = panel, CanDrag = true };
        if (Palette.Priority(t.Priority) is { } pc)
        {
            card.BorderBrush = Palette.Brush(pc);
            card.BorderThickness = new Thickness(3, 1, 1, 1);
        }
        card.DragStarting += (_, e) =>
        {
            e.Data.SetText(t.Id.ToString(CultureInfo.InvariantCulture));
            e.Data.RequestedOperation = DataPackageOperation.Move;
        };
        card.PointerEntered += (_, _) => card.Opacity = 0.85;
        card.PointerExited += (_, _) => card.Opacity = 1;
        card.Tapped += (_, e) => { e.Handled = true; TaskInvoked?.Invoke(t.Id); };
        card.ContextFlyout = CardMenu(t, bucket);
        return card;
    }

    private static StackPanel Counter(string glyph, int value) => new()
    {
        Orientation = Orientation.Horizontal, Spacing = 3,
        Children =
        {
            new FontIcon { Glyph = glyph, FontSize = 11, Foreground = Palette.Secondary },
            new TextBlock { Text = value.ToString(CultureInfo.CurrentCulture), FontSize = 12, Foreground = Palette.Secondary },
        },
    };

    private MenuFlyout CardMenu(TaskItem t, Bucket current)
    {
        var menu = new MenuFlyout();
        var open = new MenuFlyoutItem { Text = L.S("win_open"), Icon = new FontIcon { Glyph = "" } };
        open.Click += (_, _) => TaskInvoked?.Invoke(t.Id);
        menu.Items.Add(open);
        if (!t.Done && t.Id > 0)
        {
            var done = new MenuFlyoutItem { Text = L.S("action_done"), Icon = new FontIcon { Glyph = "" } };
            done.Click += async (_, _) =>
            {
                _app.Sounds.TaskDone();
                if (_project is { DoneBucketId: > 0 } p && p.DoneBucketId != current.Id) await MoveAsync(t.Id, p.DoneBucketId);
                else _app.Repo.SetDone(t.Id, true);
            };
            menu.Items.Add(done);
        }
        var targets = _buckets.Where(b => b.Id != current.Id).ToList();
        if (targets.Count > 0)
        {
            var move = new MenuFlyoutSubItem { Text = L.S("move_to"), Icon = new FontIcon { Glyph = "" } };
            foreach (var b in targets)
            {
                var item = new MenuFlyoutItem { Text = b.Title };
                item.Click += async (_, _) => await MoveAsync(t.Id, b.Id);
                move.Items.Add(item);
            }
            menu.Items.Add(move);
        }
        return menu;
    }

    private async Task MoveAsync(long taskId, long bucketId)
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
        Busy.IsActive = true;
        try
        {
            await api.MoveToBucketAsync(project.Id, _viewId, bucketId, taskId);
            // Moving into the done column marks the task done on the server: refresh the local copy.
            try { _app.Repo.ApplyServerTask(Mapping.ToTask(await api.TaskAsync(taskId))); } catch (Exception) { }
        }
        catch (Exception ex)
        {
            ShowError(AppServices.ErrorText(ex));
        }
        finally { Busy.IsActive = false; }
        if (_project?.Id == project.Id) await LoadAsync(project);
    }

    private async Task NewBucketAsync()
    {
        if (_project is null || _app.Client() is not { } api) return;
        var box = new TextBox { Header = L.S("title") };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, Title = L.S("new_bucket"), Content = box,
            PrimaryButtonText = L.S("create"), CloseButtonText = L.S("cancel"), DefaultButton = ContentDialogButton.Primary,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(box.Text)) return;
        try
        {
            await api.CreateBucketAsync(_project.Id, _viewId, box.Text.Trim());
            await LoadAsync(_project);
        }
        catch (Exception ex) { ShowError(AppServices.ErrorText(ex)); }
    }

    /// <summary>Sample board for <c>--demo</c> (no server).</summary>
    private List<Bucket> DemoBuckets(Project project)
    {
        if (Cache.TryGetValue(project.Id, out var cached)) return cached;
        var tasks = _app.Repo.Tasks().Where(t => t.ProjectId == project.Id && !t.Done).OrderBy(t => t.Id).ToList();
        var buckets = new List<Bucket>
        {
            new(-1, "To do", 0, 1, tasks.Where((_, i) => i % 3 == 0).ToList()),
            new(-2, "In progress", 3, 2, tasks.Where((_, i) => i % 3 == 1).ToList()),
            new(-3, "Review", 0, 3, tasks.Where((_, i) => i % 3 == 2).ToList()),
            new(-4, "Done", 0, 4, []),
        };
        Cache[project.Id] = buckets;
        return buckets;
    }
}
