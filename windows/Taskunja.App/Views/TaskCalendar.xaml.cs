using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;
using Taskunja.Core;
using Taskunja.Core.Logic;
using Windows.ApplicationModel.DataTransfer;

namespace Taskunja.App.Views;

/// <summary>
/// Month / week calendar of all open tasks (or the tasks of one project). Works offline on the local data:
/// drag a task to another day to reschedule it, double-click a day to add a task on that day.
/// </summary>
public sealed partial class TaskCalendar : UserControl
{
    private const int MaxChipsPerMonthCell = 4;
    private const int MaxRangeDays = 62;

    private readonly AppServices _app = AppServices.Instance;
    private DateOnly _anchor = DateOnly.FromDateTime(DateTime.Now);
    private bool _week;
    private bool _suppressRange;
    private string _signature = "";
    private int _builtRows;

    /// <summary>0 = all projects.</summary>
    public long ProjectId { get; private set; }

    /// <summary>A task chip was clicked.</summary>
    public event Action<long>? TaskInvoked;

    /// <summary>A task was moved to another day: (message, undo).</summary>
    public event Action<string, Action>? Rescheduled;

    /// <summary>A task was created by double-clicking a day.</summary>
    public event Action<long>? Created;

    public TaskCalendar()
    {
        InitializeComponent();
        Loaded += (_, _) => Build(force: true);
    }

    private static DayOfWeek FirstDay => CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public void Show(long projectId)
    {
        var changed = projectId != ProjectId;
        ProjectId = projectId;
        Build(force: changed);
    }

    /// <summary>Rebuilds the cells if the visible data changed (cheap no-op otherwise).</summary>
    public void Refresh() => Build(force: false);

    public void GoToToday()
    {
        _anchor = Today;
        Build(force: true);
    }

    private void Previous_Click(object sender, RoutedEventArgs e) => Shift(-1);
    private void Next_Click(object sender, RoutedEventArgs e) => Shift(1);
    private void Today_Click(object sender, RoutedEventArgs e) => GoToToday();

    private void Shift(int direction)
    {
        _anchor = _week ? _anchor.AddDays(7 * direction) : _anchor.AddMonths(direction);
        Build(force: true);
    }

    private void RangeBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (_suppressRange) return;
        _week = sender.SelectedItem == WeekItem;
        Build(force: true);
    }

    private void SetWeekMode(bool week, DateOnly anchor)
    {
        _week = week;
        _anchor = anchor;
        _suppressRange = true;
        RangeBar.SelectedItem = week ? WeekItem : MonthItem;
        _suppressRange = false;
        Build(force: true);
    }

    // ---- data -----------------------------------------------------------------------------

    private static DateOnly Day(DateTimeOffset d) => DateOnly.FromDateTime(d.LocalDateTime);

    /// <summary>Days a task appears on: its start…end range, otherwise its due date.</summary>
    private static IEnumerable<DateOnly> DaysOf(TaskItem t)
    {
        if (t.StartDate is { } s && t.EndDate is { } e && e >= s && Day(e).DayNumber - Day(s).DayNumber <= MaxRangeDays)
        {
            for (var d = Day(s); d <= Day(e); d = d.AddDays(1)) yield return d;
            if (t.DueDate is { } due && (Day(due) < Day(s) || Day(due) > Day(e))) yield return Day(due);
        }
        else if (t.DueDate is { } due) yield return Day(due);
        else if (t.StartDate is { } start) yield return Day(start);
        else if (t.EndDate is { } end) yield return Day(end);
    }

    private static int SortKey(TaskItem t) =>
        t.DueDate is { } d && L.HasTime(d) ? (int)d.LocalDateTime.TimeOfDay.TotalMinutes : 24 * 60 + (5 - t.Priority);

    private (DateOnly First, int Rows) Range()
    {
        var offset = ((int)_anchor.DayOfWeek - (int)FirstDay + 7) % 7;
        if (_week) return (_anchor.AddDays(-offset), 1);
        var first = new DateOnly(_anchor.Year, _anchor.Month, 1);
        var lead = ((int)first.DayOfWeek - (int)FirstDay + 7) % 7;
        var rows = (int)Math.Ceiling((lead + DateTime.DaysInMonth(first.Year, first.Month)) / 7.0);
        return (first.AddDays(-lead), rows);
    }

    // ---- building -------------------------------------------------------------------------

    private void Build(bool force)
    {
        if (!IsLoaded) return;
        var (first, rows) = Range();
        var last = first.AddDays(rows * 7 - 1);
        var projects = _app.Repo.Projects().ToDictionary(p => p.Id);

        var byDay = new Dictionary<DateOnly, List<TaskItem>>();
        var total = 0;
        foreach (var t in _app.Repo.Tasks())
        {
            if (t.Done || t.PendingDelete) continue;
            if (ProjectId > 0 && t.ProjectId != ProjectId) continue;
            var counted = false;
            foreach (var d in DaysOf(t))
            {
                if (d < first || d > last) continue;
                if (!byDay.TryGetValue(d, out var list)) byDay[d] = list = [];
                list.Add(t);
                if (!counted) { total++; counted = true; }
            }
        }
        foreach (var list in byDay.Values) list.Sort((a, b) => SortKey(a) != SortKey(b) ? SortKey(a).CompareTo(SortKey(b)) : string.Compare(a.Title, b.Title, StringComparison.CurrentCulture));

        // Skip the rebuild when nothing visible changed (Changed fires often while syncing).
        var signature = $"{first}|{rows}|{_week}|{ProjectId}|{Today}|{Palette.Dark}|" + string.Join(";", byDay.OrderBy(k => k.Key).Select(k =>
            k.Key.DayNumber + ":" + string.Join(",", k.Value.Select(t => $"{t.Id}/{t.Title.GetHashCode()}/{t.DueDate?.ToUnixTimeSeconds()}/{t.Priority}/{t.HasPendingChanges}/{projects.GetValueOrDefault(t.ProjectId)?.HexColor}"))));
        if (!force && signature == _signature) return;
        _signature = signature;

        UpdateTitle(first, last, total);
        BuildHeader();
        if (_builtRows != rows)
        {
            DaysGrid.RowDefinitions.Clear();
            DaysGrid.ColumnDefinitions.Clear();
            for (var r = 0; r < rows; r++) DaysGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            for (var c = 0; c < 7; c++) DaysGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _builtRows = rows;
        }
        DaysGrid.Children.Clear();
        for (var i = 0; i < rows * 7; i++)
        {
            var day = first.AddDays(i);
            var cell = Cell(day, byDay.GetValueOrDefault(day) ?? [], projects);
            Grid.SetRow(cell, i / 7);
            Grid.SetColumn(cell, i % 7);
            DaysGrid.Children.Add(cell);
        }
    }

    private void UpdateTitle(DateOnly first, DateOnly last, int total)
    {
        var c = CultureInfo.CurrentCulture;
        string Cap(string s) => s.Length > 0 ? char.ToUpper(s[0], c) + s[1..] : s;
        string Md(DateOnly d) => d.ToDateTime(TimeOnly.MinValue).ToString(c.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM"), c);
        PeriodText.Text = _week
            ? $"{L.S("win_week")} {ISOWeek.GetWeekOfYear(first.AddDays(3).ToDateTime(TimeOnly.MinValue))} · {Md(first)} – {Md(last)}"
            : Cap(_anchor.ToDateTime(TimeOnly.MinValue).ToString(c.DateTimeFormat.YearMonthPattern, c));
        CountText.Text = total > 0 ? $"{total} {L.S("win_open_tasks")}" : "";
    }

    private void BuildHeader()
    {
        if (WeekdayHeader.Children.Count == 7) return;
        WeekdayHeader.ColumnDefinitions.Clear();
        WeekdayHeader.Children.Clear();
        var names = CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames;
        for (var i = 0; i < 7; i++)
        {
            WeekdayHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var text = new TextBlock
            {
                Text = names[((int)FirstDay + i) % 7],
                Style = (Style)Resources["MutedStyle"],
                Margin = new Thickness(10, 0, 0, 0),
            };
            Grid.SetColumn(text, i);
            WeekdayHeader.Children.Add(text);
        }
    }

    private Border Cell(DateOnly day, List<TaskItem> tasks, Dictionary<long, Project> projects)
    {
        var isToday = day == Today;
        var otherMonth = !_week && day.Month != _anchor.Month;
        var style = (Style)Resources[isToday ? "TodayCellStyle" : otherMonth ? "OtherMonthCellStyle" : "CellStyle"];

        // Day number (today: accent badge). In week mode the weekday name is shown too.
        var number = new TextBlock
        {
            Text = _week ? $"{day.Day}. {day.ToDateTime(TimeOnly.MinValue).ToString("MMM", CultureInfo.CurrentCulture)}" : day.Day.ToString(CultureInfo.CurrentCulture),
            Style = (Style)Resources[isToday ? "TodayNumberStyle" : "DayNumberStyle"],
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        FrameworkElement head = isToday ? new Border { Style = (Style)Resources["TodayBadgeStyle"], Child = number, HorizontalAlignment = HorizontalAlignment.Left } : number;
        if (!isToday) number.HorizontalAlignment = HorizontalAlignment.Left;
        head.Margin = new Thickness(2, 0, 0, 4);

        var chips = new StackPanel { Spacing = 3 };
        var shown = _week ? tasks.Count : Math.Min(tasks.Count, tasks.Count > MaxChipsPerMonthCell ? MaxChipsPerMonthCell - 1 : MaxChipsPerMonthCell);
        foreach (var t in tasks.Take(shown)) chips.Children.Add(Chip(t, day, projects));
        if (tasks.Count > shown)
        {
            var more = new HyperlinkButton { Content = L.F("win_more", tasks.Count - shown), Style = (Style)Resources["MoreButtonStyle"] };
            more.Click += (_, _) => SetWeekMode(true, day);
            chips.Children.Add(more);
        }

        var body = new Grid();
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        body.Children.Add(head);
        var scroller = new ScrollViewer
        {
            Content = chips,
            VerticalScrollBarVisibility = _week ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden,
            VerticalScrollMode = _week ? ScrollMode.Auto : ScrollMode.Disabled,
            HorizontalScrollMode = ScrollMode.Disabled,
        };
        Grid.SetRow(scroller, 1);
        body.Children.Add(scroller);

        var cell = new Border { Style = style, Child = body, AllowDrop = true, Tag = day };
        cell.DragEnter += (_, e) =>
        {
            e.AcceptedOperation = DataPackageOperation.Move;
            if (e.DragUIOverride is { } ui) { ui.Caption = L.DayHeader(day); ui.IsGlyphVisible = false; }
            if (!isToday) cell.Style = (Style)Resources["DropTargetCellStyle"];
        };
        cell.DragOver += (_, e) => e.AcceptedOperation = DataPackageOperation.Move;
        cell.DragLeave += (_, _) => cell.Style = style;
        cell.Drop += async (_, e) =>
        {
            cell.Style = style;
            if (!e.DataView.Contains(StandardDataFormats.Text)) return;
            var text = await e.DataView.GetTextAsync();
            if (long.TryParse(text, out var id)) MoveTo(id, day);
        };
        cell.DoubleTapped += async (_, e) =>
        {
            if (e.OriginalSource is FrameworkElement fe && fe.DataContext is TaskItem) return;
            e.Handled = true;
            await NewTaskAsync(day);
        };
        return cell;
    }

    private Border Chip(TaskItem t, DateOnly day, Dictionary<long, Project> projects)
    {
        var project = projects.GetValueOrDefault(t.ProjectId);
        var color = Palette.Parse(t.HexColor) ?? Palette.Parse(project?.HexColor) ?? Palette.Priority(t.Priority);
        var overdue = t.DueDate is { } due && due < DateTimeOffset.Now && Day(due) == day;

        var text = new TextBlock
        {
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = _week ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MaxLines = _week ? 3 : 1,
            FontSize = 12,
        };
        if (t.DueDate is { } d && L.HasTime(d) && Day(d) == day)
            text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = L.Time(d) + "  ", Foreground = overdue ? Palette.Brush(Palette.Overdue) : Palette.Secondary });
        text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = t.Title });
        if (overdue) text.Foreground = Palette.Brush(Palette.Overdue);
        if (t.Priority >= 3) text.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;

        FrameworkElement content = text;
        if (_week && (project is not null || t.Labels.Count > 0))
        {
            var meta = new TextBlock
            {
                Text = string.Join(" · ", new[] { ProjectId == 0 ? project?.Title : null }.Concat(t.Labels.Select(l => l.Title)).Where(s => !string.IsNullOrEmpty(s))),
                FontSize = 11,
                Foreground = Palette.Secondary,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var stack = new StackPanel { Spacing = 1 };
            stack.Children.Add(text);
            if (meta.Text.Length > 0) stack.Children.Add(meta);
            content = stack;
        }

        var chip = new Border
        {
            Style = (Style)Resources["ChipStyle"],
            BorderBrush = color is { } c ? Palette.Brush(c) : Palette.Outline,
            Child = content,
            CanDrag = true,
            DataContext = t,
        };
        ToolTipService.SetToolTip(chip, t.DueDate is { } dd ? $"{t.Title}\n{L.Friendly(dd)}" + (project is null ? "" : $" · {project.Title}") : t.Title);
        chip.PointerEntered += (_, _) => chip.Opacity = 0.8;
        chip.PointerExited += (_, _) => chip.Opacity = 1;
        chip.Tapped += (_, e) => { e.Handled = true; TaskInvoked?.Invoke(t.Id); };
        chip.DoubleTapped += (_, e) => e.Handled = true;
        chip.DragStarting += (_, e) =>
        {
            e.Data.SetText(t.Id.ToString(CultureInfo.InvariantCulture));
            e.Data.RequestedOperation = DataPackageOperation.Move;
        };
        chip.ContextFlyout = ChipMenu(t);
        return chip;
    }

    private MenuFlyout ChipMenu(TaskItem t)
    {
        var menu = new MenuFlyout();
        void Item(string text, string glyph, Action action)
        {
            var item = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        Item(L.S("win_open"), "", () => TaskInvoked?.Invoke(t.Id));
        Item(L.S("action_done"), "", () => { _app.Repo.SetDone(t.Id, true); _app.Sounds.TaskDone(); });
        Item(L.S("tab_today"), "", () => MoveTo(t.Id, Today));
        Item(L.S("tomorrow"), "", () => MoveTo(t.Id, Today.AddDays(1)));
        menu.Items.Add(new MenuFlyoutSeparator());
        Item(L.S("delete"), "", () => _app.Repo.Delete(t.Id));
        return menu;
    }

    // ---- actions --------------------------------------------------------------------------

    private void MoveTo(long id, DateOnly day)
    {
        if (_app.Repo.Get(id) is not { } before) return;
        if (before.DueDate is { } due && Day(due) == day) return;
        if (before.DueDate is null && before.StartDate is { } s && before.EndDate is { } e)
        {
            // Range task without due date: move the whole range.
            var delta = TimeSpan.FromDays(day.DayNumber - Day(s).DayNumber);
            _app.Repo.Update(before with { StartDate = s + delta, EndDate = e + delta });
        }
        else _app.Repo.Reschedule(id, day);
        Rescheduled?.Invoke(L.S("task_rescheduled"), () => _app.Repo.Update(before));
    }

    private async Task NewTaskAsync(DateOnly day)
    {
        var box = new TextBox { PlaceholderText = L.S("quick_add_hint"), MinWidth = 380 };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = L.F("win_new_task_on", L.LongDate(day)),
            Content = box,
            PrimaryButtonText = L.S("create"),
            CloseButtonText = L.S("cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };
        box.KeyDown += (_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Enter || string.IsNullOrWhiteSpace(box.Text)) return;
            e.Handled = true;
            dialog.Hide();
            Create(box.Text, day);
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(box.Text)) Create(box.Text, day);
    }

    private void Create(string text, DateOnly day)
    {
        if (text.Length == 0) return;
        try
        {
            var parsed = QuickAddParser.Parse(text);
            var id = _app.Repo.QuickAdd(text.Trim(), ProjectId);
            // Without an explicit date in the text the task lands on the clicked day.
            if (parsed.DueDate is null) _app.Repo.Reschedule(id, day);
            Created?.Invoke(id);
        }
        catch (InvalidOperationException) { /* no project yet – sync first */ }
    }
}
