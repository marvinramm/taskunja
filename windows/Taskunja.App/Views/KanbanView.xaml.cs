using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;
using Taskunja.Core;
using Taskunja.Core.Api;
using Windows.ApplicationModel.DataTransfer;

namespace Taskunja.App.Views;

/// <summary>Kanban board of a project (online). Cards can be dragged between columns.</summary>
public sealed partial class KanbanView : UserControl
{
    private readonly AppServices _app = AppServices.Instance;
    private Project? _project;
    private long _viewId;

    public KanbanView()
    {
        InitializeComponent();
    }

    public async Task LoadAsync(Project project)
    {
        _project = project;
        if (_app.Client() is not { } api) return;
        Busy.IsActive = true;
        ErrorBar.IsOpen = false;
        try
        {
            _viewId = project.KanbanViewId > 0 ? project.KanbanViewId
                : (await api.ProjectViewsAsync(project.Id)).FirstOrDefault(v => v.Kind == "kanban")?.Id ?? 0;
            if (_viewId == 0) return;
            var json = await api.ViewTasksAsync(project.Id, _viewId);
            var buckets = json.EnumerateArray()
                .Select(e => e.Deserialize(ApiJson.Default.BucketDto)!)
                .OrderBy(b => b.Position)
                .Select(b => new Bucket(b.Id, b.Title, b.Limit, b.Position, b.Tasks?.Select(t => Mapping.ToTask(t)).ToList() ?? []))
                .ToList();
            Render(buckets);
        }
        catch (Exception ex)
        {
            ErrorBar.Message = ex is OfflineException ? L.S("win_kanban_offline") : AppServices.ErrorText(ex);
            ErrorBar.IsOpen = true;
        }
        finally { Busy.IsActive = false; }
    }

    private void Render(List<Bucket> buckets)
    {
        Columns.Children.Clear();
        foreach (var b in buckets) Columns.Children.Add(Column(b));

        // "New column"
        var add = new Button { VerticalAlignment = VerticalAlignment.Top, Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { new FontIcon { Glyph = "", FontSize = 12 }, new TextBlock { Text = L.S("new_bucket") } } } };
        add.Click += async (_, _) => await NewBucketAsync();
        Columns.Children.Add(add);
    }

    private Border Column(Bucket bucket)
    {
        var list = new StackPanel { Spacing = 8 };
        foreach (var t in bucket.Tasks) list.Children.Add(Card(t));

        var header = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        header.Children.Add(new TextBlock { Text = bucket.Title, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] });
        header.Children.Add(new TextBlock
        {
            Text = bucket.Limit > 0 ? $"{bucket.Tasks.Count}/{bucket.Limit}" : bucket.Tasks.Count.ToString(),
            HorizontalAlignment = HorizontalAlignment.Right,
            Foreground = Palette.Secondary,
        });

        var content = new StackPanel();
        content.Children.Add(header);
        content.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        var column = new Border
        {
            Width = 280,
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(8),
            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorSecondaryBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            BorderThickness = new Thickness(1),
            Child = content,
            AllowDrop = true,
            Tag = bucket.Id,
        };
        column.DragOver += (_, e) => e.AcceptedOperation = DataPackageOperation.Move;
        column.Drop += async (_, e) =>
        {
            if (!e.DataView.Contains(StandardDataFormats.Text)) return;
            var text = await e.DataView.GetTextAsync();
            if (long.TryParse(text, out var taskId)) await MoveAsync(taskId, bucket.Id);
        };
        return column;
    }

    private Border Card(TaskItem t)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock { Text = t.Title, TextWrapping = TextWrapping.Wrap, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis });
        var meta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (t.DueDate is { } d)
        {
            var overdue = !t.Done && d < DateTimeOffset.Now;
            meta.Children.Add(new TextBlock
            {
                Text = L.Friendly(d), FontSize = 12,
                Foreground = overdue ? Palette.Brush(Palette.Overdue) : Palette.Secondary,
            });
        }
        foreach (var l in t.Labels.Take(3))
            meta.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 0, 6, 1),
                Background = Palette.Brush((Palette.Parse(l.HexColor) ?? Windows.UI.Color.FromArgb(255, 0x60, 0x60, 0x70)) with { A = 40 }),
                Child = new TextBlock { Text = l.Title, FontSize = 11, Foreground = Palette.Brush(l.HexColor) ?? Palette.Secondary },
            });
        if (meta.Children.Count > 0) panel.Children.Add(meta);

        var card = new Border
        {
            Padding = new Thickness(12, 10, 12, 10),
            CornerRadius = new CornerRadius(6),
            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
            BorderBrush = Palette.Priority(t.Priority) is { } pc ? Palette.Brush(pc) : (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            BorderThickness = new Thickness(Palette.Priority(t.Priority) is null ? 1 : 3, 1, 1, 1),
            Child = panel,
            CanDrag = true,
        };
        card.DragStarting += (_, e) =>
        {
            e.Data.SetText(t.Id.ToString());
            e.Data.RequestedOperation = DataPackageOperation.Move;
        };
        card.DoubleTapped += (_, _) => App.Current!.Window!.ShowAndFocus(t.Id);
        return card;
    }

    private async Task MoveAsync(long taskId, long bucketId)
    {
        if (_project is null || _app.Client() is not { } api) return;
        Busy.IsActive = true;
        try
        {
            await api.MoveToBucketAsync(_project.Id, _viewId, bucketId, taskId);
            // Moving into the done column marks the task done on the server: refresh the local copy.
            try { _app.Repo.ApplyServerTask(Mapping.ToTask(await api.TaskAsync(taskId))); } catch (Exception) { }
            await LoadAsync(_project);
        }
        catch (Exception ex)
        {
            ErrorBar.Message = AppServices.ErrorText(ex);
            ErrorBar.IsOpen = true;
        }
        finally { Busy.IsActive = false; }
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
        catch (Exception ex)
        {
            ErrorBar.Message = AppServices.ErrorText(ex);
            ErrorBar.IsOpen = true;
        }
    }
}
