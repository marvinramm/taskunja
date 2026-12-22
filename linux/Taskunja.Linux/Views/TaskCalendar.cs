using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Taskunja.App.Controls;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;
using Taskunja.Core;
using Taskunja.Core.Logic;

namespace Taskunja.App.Views;

/// <summary>
/// Month / week calendar of all open tasks (or the tasks of one project). Works offline on the local data:
/// drag a task to another day to reschedule it, double-click a day to add a task on that day.
/// </summary>
public sealed class TaskCalendar : UserControl
{
    private const int MaxRangeDays = 62;
    private const double ChipHeight = 25;

    private readonly AppServices _app = AppServices.Instance;
    private readonly MainWindow _window;
    private readonly TextBlock _period = Ui.Text("", "h2"), _count = Ui.Text("", "caption");
    private readonly RadioButton _monthButton, _weekButton;
    private readonly UniformGrid _header = new() { Rows = 1, Columns = 7 };
    private readonly UniformGrid _days = new() { Columns = 7, Margin = new Thickness(0, 0, 0, 12) };
    private DateOnly _anchor = Today;
    private bool _week;
    private string _signature = "";
    private int _chipsPerCell = 4;

    /// <summary>0 = all projects.</summary>
    public long ProjectId { get; private set; }

    /// <summary>A task chip was clicked.</summary>
    public event Action<long>? TaskInvoked;

    /// <summary>A task was moved to another day: (message, undo).</summary>
    public event Action<string, Action>? Rescheduled;

    /// <summary>A task was created by double-clicking a day.</summary>
    public event Action<long>? Created;

    private static DayOfWeek FirstDay => CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public TaskCalendar(MainWindow window)
    {
        _window = window;
        _monthButton = new RadioButton { Content = L.S("win_month"), GroupName = "range", IsChecked = true };
        _weekButton = new RadioButton { Content = L.S("win_week"), GroupName = "range" };
        _weekButton.IsCheckedChanged += (_, _) =>
        {
            _week = _weekButton.IsChecked == true;
            Build();
        };
        var toolbar = Ui.Columns("Auto,Auto,Auto,*,Auto", 6,
            Ui.IconButton("chevron_left", L.S("win_previous"), () => Shift(-1)),
            Ui.Button(L.S("tab_today"), () => { _anchor = Today; Build(); }),
            Ui.IconButton("chevron_right", L.S("next"), () => Shift(1)),
            Ui.Row(10, _period, _count), Ui.Row(12, _monthButton, _weekButton));

        var names = CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames;
        for (var i = 0; i < 7; i++)
        {
            var text = Ui.Text(names[((int)FirstDay + i) % 7], "caption");
            text.Margin = new Thickness(10, 0, 0, 0);
            _header.Children.Add(text);
        }
        Content = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*"), RowSpacing = 6, Children = { toolbar, _header.At(row: 1), _days.At(row: 2) } };
        _days.SizeChanged += (_, _) =>
        {
            if (FitChips() != _chipsPerCell) Build();
        };
    }

    public void Show(long projectId)
    {
        ProjectId = projectId;
        Build();
    }

    /// <summary>Rebuilds the cells if the visible data changed (cheap no-op otherwise).</summary>
    public void Refresh() => Build();

    private void Shift(int direction)
    {
        _anchor = _week ? _anchor.AddDays(7 * direction) : _anchor.AddMonths(direction);
        Build();
    }

    internal void ShowWeek(DateOnly day)
    {
        _anchor = day;
        if (_week) Build();
        else _weekButton.IsChecked = true;
    }

    // ---- data -----------------------------------------------------------------------------

    private static DateOnly Day(DateTimeOffset d) => DateOnly.FromDateTime(d.LocalDateTime);

    /// <summary>Days a task appears on: its start…end range, otherwise its due date.</summary>
    internal static IEnumerable<DateOnly> DaysOf(TaskItem t)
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
        if (_week) return (_anchor.AddDays(-(((int)_anchor.DayOfWeek - (int)FirstDay + 7) % 7)), 1);
        var first = new DateOnly(_anchor.Year, _anchor.Month, 1);
        var lead = ((int)first.DayOfWeek - (int)FirstDay + 7) % 7;
        return (first.AddDays(-lead), (int)Math.Ceiling((lead + DateTime.DaysInMonth(first.Year, first.Month)) / 7.0));
    }

    /// <summary>How many tasks fit into a month cell at the current window size.</summary>
    private int FitChips()
    {
        if (_days.Bounds.Height <= 0) return _chipsPerCell;
        return Math.Clamp((int)((_days.Bounds.Height / Range().Rows - 42) / ChipHeight), 1, 12);
    }

    // ---- building -------------------------------------------------------------------------

    private void Build()
    {
        var (first, rows) = Range();
        var last = first.AddDays(rows * 7 - 1);
        var projects = _app.Repo.Projects().ToDictionary(p => p.Id);
        _chipsPerCell = FitChips();

        var byDay = new Dictionary<DateOnly, List<TaskItem>>();
        var visible = new HashSet<long>();
        foreach (var t in TaskFilters.Open(_app.Repo.Tasks()))
        {
            if (ProjectId > 0 && t.ProjectId != ProjectId) continue;
            foreach (var d in DaysOf(t))
            {
                if (d < first || d > last) continue;
                if (!byDay.TryGetValue(d, out var list)) byDay[d] = list = [];
                list.Add(t);
                visible.Add(t.Id);
            }
        }
        foreach (var list in byDay.Values)
            list.Sort((a, b) => SortKey(a) != SortKey(b) ? SortKey(a).CompareTo(SortKey(b)) : string.Compare(a.Title, b.Title, StringComparison.CurrentCulture));

        // Skip the rebuild when nothing visible changed (Changed fires often while syncing).
        var signature = $"{first}|{rows}|{_week}|{_anchor.Month}|{ProjectId}|{Today}|{Palette.Dark}|{_chipsPerCell}|" + string.Join(";", byDay.OrderBy(k => k.Key).Select(k =>
            k.Key.DayNumber + ":" + string.Join(",", k.Value.Select(t =>
                $"{t.Id}/{t.Title}/{t.DueDate?.ToUnixTimeSeconds()}/{t.Priority}/{t.HexColor}/{projects.GetValueOrDefault(t.ProjectId)?.HexColor}/{string.Join("+", t.Labels.Select(l => l.Title))}"))));
        if (signature == _signature) return;
        _signature = signature;

        UpdateTitle(first, last, visible.Count);
        _days.Rows = rows;
        _days.Children.Clear();
        for (var i = 0; i < rows * 7; i++)
        {
            var day = first.AddDays(i);
            _days.Children.Add(Cell(day, byDay.GetValueOrDefault(day) ?? [], projects));
        }
    }

    private void UpdateTitle(DateOnly first, DateOnly last, int total)
    {
        var c = CultureInfo.CurrentCulture;
        string Md(DateOnly d) => d.ToDateTime(TimeOnly.MinValue).ToString(c.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM"), c);
        var month = _anchor.ToDateTime(TimeOnly.MinValue).ToString(c.DateTimeFormat.YearMonthPattern, c);
        _period.Text = _week
            ? $"{L.S("win_week")} {ISOWeek.GetWeekOfYear(first.AddDays(3).ToDateTime(TimeOnly.MinValue))} · {Md(first)} – {Md(last)}"
            : char.ToUpper(month[0], c) + month[1..];
        _count.Text = total > 0 ? $"{total} {L.S("win_open_tasks")}" : "";
    }

    private Border Cell(DateOnly day, List<TaskItem> tasks, Dictionary<long, Project> projects)
    {
        var isToday = day == Today;
        var number = Ui.Text(_week ? $"{day.Day}. {day.ToDateTime(TimeOnly.MinValue).ToString("MMM", CultureInfo.CurrentCulture)}" : day.Day.ToString(CultureInfo.CurrentCulture), "strong");
        number.FontSize = 13;
        Control head = number;
        if (isToday)
        {
            number.Foreground = Palette.Dark ? Brushes.Black : Brushes.White;
            number.HorizontalAlignment = HorizontalAlignment.Center;
            head = new Border { Child = number, Background = Palette.Accent, CornerRadius = new CornerRadius(11), MinWidth = 22, Height = 22, Padding = new Thickness(5, 0) };
        }
        head.HorizontalAlignment = HorizontalAlignment.Left;
        head.Margin = new Thickness(2, 0, 0, 4);

        var chips = new StackPanel { Spacing = 3 };
        var shown = _week || tasks.Count <= _chipsPerCell ? tasks.Count : _chipsPerCell - 1;
        foreach (var t in tasks.Take(shown)) chips.Children.Add(Chip(t, day, projects));
        if (tasks.Count > shown)
        {
            var more = Ui.Button(L.F("win_more", tasks.Count - shown), () => ShowWeek(day), "link");
            more.FontSize = 12;
            chips.Children.Add(more);
        }

        Control body = _week ? new ScrollViewer { Content = chips } : chips;
        var cell = new Border { Tag = day, Child = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { head, body.At(row: 1) } } }.Cls("cell");
        cell.Classes.Set("today", isToday);
        cell.Classes.Set("other", !_week && day.Month != _anchor.Month);
        TaskDrag.Target(cell, id => MoveTo(id, day));
        cell.DoubleTapped += (_, e) =>
        {
            e.Handled = true;
            NewTaskAsync(day).Fire();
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
            TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = _week ? TextWrapping.Wrap : TextWrapping.NoWrap, MaxLines = _week ? 3 : 1, FontSize = 12,
            FontWeight = t.Priority >= 3 ? FontWeight.SemiBold : FontWeight.Normal,
            Inlines = [],
        };
        if (t.DueDate is { } d && L.HasTime(d) && Day(d) == day)
            text.Inlines.Add(new Run(L.Time(d) + "  ") { Foreground = overdue ? Palette.Brush(Palette.Overdue) : Palette.Secondary });
        text.Inlines.Add(new Run(t.Title));
        if (overdue) text.Foreground = Palette.Brush(Palette.Overdue);

        var content = Ui.Col(1, text);
        var meta = string.Join(" · ", t.Labels.Select(l => l.Title).Prepend(ProjectId == 0 ? project?.Title ?? "" : "").Where(s => s.Length > 0));
        if (_week && meta.Length > 0) content.Children.Add(new TextBlock { Text = meta, FontSize = 11, Foreground = Palette.Secondary, TextTrimming = TextTrimming.CharacterEllipsis });

        var chip = new Border { BorderBrush = color is { } c ? Palette.Brush(c) : Palette.Outline, Child = content, Tag = t.Id }.Cls("cchip")
            .Tip(t.DueDate is { } dd ? $"{t.Title}\n{L.Friendly(dd)}" + (project is null ? "" : $" · {project.Title}") : t.Title);
        TaskDrag.Source(chip, t.Id, () => TaskInvoked?.Invoke(t.Id));
        chip.DoubleTapped += (_, e) => e.Handled = true;

        var menu = new MenuFlyout();
        menu.Items.Add(Ui.Item(L.S("win_open"), "open", () => TaskInvoked?.Invoke(t.Id)));
        menu.Items.Add(Ui.Item(L.S("action_done"), "checkmark", () => { _app.Repo.SetDone(t.Id, true); _app.Sounds.TaskDone(); }));
        menu.Items.Add(Ui.Item(L.S("tab_today"), "calendar_day", () => MoveTo(t.Id, Today)));
        menu.Items.Add(Ui.Item(L.S("tomorrow"), "calendar_agenda", () => MoveTo(t.Id, Today.AddDays(1))));
        menu.Items.Add(new Separator());
        menu.Items.Add(Ui.Item(L.S("delete"), "delete", () => _app.Repo.Delete(t.Id)));
        chip.ContextFlyout = menu;
        return chip;
    }

    // ---- actions --------------------------------------------------------------------------

    internal void MoveTo(long id, DateOnly day)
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
        var box = new TextBox { PlaceholderText = L.S("quick_add_hint") };
        if (await _window.Dialogs.PromptAsync(L.F("win_new_task_on", L.LongDate(day)), box, box, L.S("create")) is { } text) Create(text, day);
    }

    internal void Create(string text, DateOnly day)
    {
        try
        {
            var id = _app.Repo.QuickAdd(text, ProjectId);
            // Without an explicit date in the text the task lands on the clicked day.
            if (QuickAddParser.Parse(text).DueDate is null) _app.Repo.Reschedule(id, day);
            Created?.Invoke(id);
        }
        catch (InvalidOperationException) { /* no project yet – sync first */ }
    }
}
