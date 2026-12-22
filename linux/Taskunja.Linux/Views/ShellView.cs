using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Taskunja.App.Controls;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;
using Taskunja.Core;
using Taskunja.Core.Api;
using Taskunja.Core.Logic;

namespace Taskunja.App.Views;

/// <summary>Main screen: navigation, task list / board / calendar and the detail pane.</summary>
public sealed class ShellView : UserControl, IDisposable
{
    private enum Mode { List, Kanban, Calendar }

    /// <summary>An entry of the navigation list. Records compare by content, so unchanged entries keep their selection.</summary>
    internal sealed record NavEntry(string Tag, string Text, string Icon = "", string? Color = null, int Count = 0, int Level = 0, bool HasChildren = false, bool Expanded = false)
    {
        public bool IsHeader => Tag.Length == 0;
    }

    private readonly AppServices _app = AppServices.Instance;
    private readonly MainWindow _window;
    private readonly DispatcherTimer _refreshTimer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private readonly DispatcherTimer _messageTimer = new() { Interval = TimeSpan.FromSeconds(6) };
    private readonly HashSet<string> _collapsed = ["labels"];

    private readonly Border _sidebar;
    private readonly ListBox _nav = new ListBox().Cls("plain");
    private readonly Border _pending;
    private readonly ProgressBar _syncing = new ProgressBar { IsIndeterminate = true, MinWidth = 0, IsVisible = false }.Cls("thin");
    private readonly Button _syncButton, _settingsButton;
    private readonly Grid _listArea;
    private readonly ContentControl _settings = new() { IsVisible = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly Border _detailBorder;
    private readonly StackPanel _titlePanel;
    private readonly TextBlock _title = Ui.Text("", "h1"), _subtitle = Ui.Text("", "muted");
    private readonly Border _hero;
    private readonly TextBlock _heroGreeting, _heroDate, _heroSummary, _heroCount;
    private readonly Button _moveOverdue;
    private readonly StackPanel _modeBar;
    private readonly ToggleButton _modeList, _modeKanban, _modeCalendar, _showDone;
    private readonly Button _sort;
    private readonly ScrollViewer _weekStripScroller;
    private readonly StackPanel _weekStrip = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    private readonly StackPanel _empty;
    private readonly TextBlock _emptyTitle = Ui.Text("", "h2"), _emptySubtitle = Ui.Wrapped("", "muted");
    private readonly Border _message;
    private readonly TextBlock _messageText = Ui.Wrapped("");
    private readonly Button _undoButton;

    private Mode _mode = Mode.List;
    private Action? _undo;
    private bool _suppress;
    private string _stripSignature = "";

    internal TasksViewModel Vm { get; } = new();
    internal TextBox Search { get; } = new() { PlaceholderText = L.S("search_hint") };
    internal QuickAddBox QuickAdd { get; } = new();
    internal ListBox TaskList { get; } = new ListBox().Cls("plain");
    internal KanbanView Kanban { get; }
    internal TaskCalendar Calendar { get; }
    internal TaskDetailPane Detail { get; } = new();
    internal IReadOnlyList<NavEntry> NavEntries { get; private set; } = [];
    internal string? Message => _message.IsVisible ? _messageText.Text : null;
    internal bool DetailOpen => _detailBorder.IsVisible;

    /// <summary>What is shown: "today", "p:3", "settings" …</summary>
    public string CurrentTag { get; private set; } = "";

    public ShellView(MainWindow window, string? view)
    {
        _window = window;
        Kanban = new KanbanView(window) { IsVisible = false };
        Calendar = new TaskCalendar(window) { IsVisible = false };

        // ---- navigation
        _nav.ItemTemplate = new FuncDataTemplate<NavEntry>((e, _) => e is null ? null : NavItem(e));
        _nav.SelectionChanged += (_, _) =>
        {
            if (!_suppress && _nav.SelectedItem is NavEntry e) Navigate(e.Tag);
        };
        _nav.ContainerPrepared += (_, e) => e.Container.IsEnabled = e.Container.DataContext is not NavEntry { IsHeader: true } && e.Index < NavEntries.Count && !NavEntries[e.Index].IsHeader;
        _nav.ContextRequested += OnNavContext;
        AutomationProperties.SetName(Search, L.S("tab_search"));
        Search.InnerLeftContent = new Icon("search") { Margin = new Thickness(9, 0, 0, 0) }.Cls("muted");
        Search.TextChanged += (_, _) => SearchChanged();
        Search.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Down) { TaskList.Focus(NavigationMethod.Tab); e.Handled = true; } };
        _pending = new Border { Child = new TextBlock(), IsVisible = false }.Cls("badge", "accent");
        _syncButton = SideButton("arrow_sync", L.S("sync_now"), () => _app.SyncNowAsync().Fire(), _pending);
        _settingsButton = SideButton("settings", L.S("settings"), () => Navigate("settings"));
        var brand = Ui.Row(10, new Image { Source = MainWindow.LoadLogo(), Width = 24, Height = 24 }, Ui.Text("Taskunja", "strong"));
        brand.Margin = new Thickness(6, 2, 0, 0);
        _sidebar = new Border
        {
            Width = 264, Padding = new Thickness(10, 12, 10, 8),
            Child = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"), RowSpacing = 10,
                Children =
                {
                    brand, Search.At(row: 1), _nav.At(row: 2),
                    Ui.Col(0, _syncing, SideButton("add", L.S("new_project"), () => NewProjectAsync().Fire()), _syncButton, _settingsButton).At(row: 3),
                },
            },
        }.Res(Border.BackgroundProperty, "SidebarBg");

        // ---- header: title, or the greeting card on "Today"
        _subtitle.TextTrimming = TextTrimming.CharacterEllipsis;
        _titlePanel = Ui.Col(0, _title, _subtitle);
        TextBlock White(double size, FontWeight weight) => new() { FontSize = size, FontWeight = weight, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
        _heroGreeting = White(26, FontWeight.SemiBold);
        _heroDate = White(14, FontWeight.Normal);
        _heroSummary = White(14, FontWeight.SemiBold);
        _heroSummary.Margin = new Thickness(0, 8, 0, 0);
        _heroCount = White(32, FontWeight.SemiBold);
        _heroCount.HorizontalAlignment = HorizontalAlignment.Center;
        _heroCount.VerticalAlignment = VerticalAlignment.Center;
        _moveOverdue = Ui.Button(L.S("move_all_to_today"), MoveOverdue, "hero");
        _moveOverdue.Margin = new Thickness(0, 10, 0, 0);
        _hero = new Border
        {
            CornerRadius = new CornerRadius(12), Padding = new Thickness(24, 18),
            Child = Ui.Columns("*,Auto", 20, Ui.Col(2, _heroGreeting, _heroDate, _heroSummary, _moveOverdue), new Border
            {
                Width = 80, Height = 80, CornerRadius = new CornerRadius(40), VerticalAlignment = VerticalAlignment.Center, BorderThickness = new Thickness(1),
                Background = Palette.Brush(Color.FromArgb(0x33, 255, 255, 255)), BorderBrush = Palette.Brush(Color.FromArgb(0x55, 255, 255, 255)), Child = _heroCount,
            }),
        }.Res(Border.BackgroundProperty, "BrandGradient");

        // ---- toolbar
        ToggleButton ModeButton(string icon, string text, Mode mode)
        {
            var b = new ToggleButton { Content = Ui.Row(6, new Icon(icon, 15), Ui.Text(text)) };
            b.Click += (_, _) => { if (mode != _mode) SetMode(mode, remember: true); else SyncModeButtons(); };
            return b;
        }
        _modeList = ModeButton("text_bullet_list_square", L.S("win_list"), Mode.List);
        _modeKanban = ModeButton("board", L.S("win_kanban"), Mode.Kanban);
        _modeCalendar = ModeButton("calendar_month", L.S("win_calendar"), Mode.Calendar);
        _modeBar = Ui.Row(2, _modeList, _modeKanban, _modeCalendar);
        _modeBar.Margin = new Thickness(0, 0, 8, 0);
        _showDone = new ToggleButton { Content = new Icon("checkmark_circle", 18), Padding = new Thickness(7) }.Tip(L.S("show_done"));
        _showDone.Click += (_, _) => ShowDoneAsync().Fire();
        var sortMenu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        foreach (var (sort, key) in new[] { (ListSort.Due, "sort_due"), (ListSort.Priority, "sort_priority"), (ListSort.Title, "sort_title") })
        {
            var item = new MenuItem { Header = L.S(key), ToggleType = MenuItemToggleType.Radio, GroupName = "sort", IsChecked = sort == Vm.Sort };
            item.Click += (_, _) => { Vm.Sort = sort; Vm.Refresh(); };
            sortMenu.Items.Add(item);
        }
        _sort = new Button { Content = new Icon("arrow_sort", 18), Padding = new Thickness(7), Flyout = sortMenu }.Tip(L.S("sort"));
        var toolbar = Ui.Row(4, _modeBar, _showDone, _sort);
        toolbar.VerticalAlignment = VerticalAlignment.Top;

        // ---- list
        _weekStripScroller = new ScrollViewer { Content = _weekStrip, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        TaskList.ItemTemplate = new FuncDataTemplate<RowBase>((row, _) => row switch
        {
            TaskRow t => new TaskRowView(t, ToggleDone),
            HeaderRow h => new TextBlock { Text = h.Text, Foreground = h.Brush, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 14, 0, 2) },
            _ => null,
        });
        TaskList.Margin = new Thickness(-10, 0);
        TaskList.ContainerPrepared += (_, e) => e.Container.IsEnabled = e.Index >= Vm.Rows.Count || Vm.Rows[e.Index] is not HeaderRow;
        TaskList.SelectionChanged += (_, _) => { if (TaskList.SelectedItem is TaskRow row) OpenDetail(row.Id); };
        TaskList.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
        // A right click only opens the menu; without this it would also select the row and open the details.
        TaskList.AddHandler(PointerPressedEvent, (_, e) => e.Handled = e.GetCurrentPoint(TaskList).Properties.IsRightButtonPressed, RoutingStrategies.Tunnel);
        _nav.AddHandler(PointerPressedEvent, (_, e) => e.Handled = e.GetCurrentPoint(_nav).Properties.IsRightButtonPressed, RoutingStrategies.Tunnel);
        TaskList.ContextRequested += OnRowContext;
        _emptyTitle.HorizontalAlignment = HorizontalAlignment.Center;
        _emptySubtitle.TextAlignment = TextAlignment.Center;
        _emptySubtitle.MaxWidth = 360;
        _empty = Ui.Col(12, new Icon("checkmark_circle", 52) { HorizontalAlignment = HorizontalAlignment.Center }.Cls("accent"), _emptyTitle, _emptySubtitle);
        _empty.HorizontalAlignment = HorizontalAlignment.Center;
        _empty.VerticalAlignment = VerticalAlignment.Center;

        // ---- message with undo
        _undoButton = Ui.Button(L.S("undo"), () =>
        {
            var undo = _undo;
            HideMessage();
            undo?.Invoke();
        });
        _message = new Border { IsVisible = false, Margin = new Thickness(0, 0, 0, 16), VerticalAlignment = VerticalAlignment.Bottom, BoxShadow = BoxShadows.Parse("0 4 16 0 #40000000"), Padding = new Thickness(14, 8), Child = Ui.Columns("*,Auto,Auto", 8, _messageText, _undoButton, Ui.IconButton("dismiss", L.S("win_close"), HideMessage)) }.Cls("card");
        _messageTimer.Tick += (_, _) => HideMessage();

        _listArea = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"), RowSpacing = 12, Margin = new Thickness(28, 16, 28, 0),
            Children =
            {
                new Panel { Children = { Ui.Columns("*,Auto", 8, _titlePanel, toolbar), _hero } },
                Ui.Col(12, _weekStripScroller, QuickAdd).At(row: 1),
                TaskList.At(row: 2), _empty.At(row: 2), Kanban.At(row: 2), Calendar.At(row: 2), _message.At(row: 2),
            },
        };
        _detailBorder = new Border { Width = 390, BorderThickness = new Thickness(1, 0, 0, 0), IsVisible = false, Child = Detail }
            .Res(Border.BackgroundProperty, "CardBg").Res(Border.BorderBrushProperty, "CardBorder");
        Content = Ui.Columns("Auto,*,Auto", 0, _sidebar, new Panel { Children = { _listArea, _settings } }, _detailBorder);
        SizeChanged += (_, _) => FitColumns();

        // ---- events
        _refreshTimer.Tick += (_, _) => { _refreshTimer.Stop(); RefreshAll(); };
        // Coalesce bursts of repository changes into one UI refresh.
        _app.Repo.Changed += ScheduleRefresh;
        _app.SyncFinished += OnSyncFinished;
        _app.Sync.RunningChanged += OnSyncRunning;
        QuickAdd.Created += _ => ShowMessage(L.S("task_created"));
        Detail.CloseRequested += CloseDetail;
        Detail.Deleted += t => ShowMessage(L.S("task_deleted"), () => _app.Repo.Restore(t));
        Kanban.TaskInvoked += OpenDetail;
        Calendar.TaskInvoked += OpenDetail;
        Calendar.Rescheduled += (message, undo) => ShowMessage(message, undo);
        Calendar.Created += _ => ShowMessage(L.S("task_created"));
        _window.AddHandler(KeyDownEvent, OnShortcut, RoutingStrategies.Tunnel);

        RebuildNav();
        Navigate(view ?? Program.Options.GetValueOrDefault("view", "today"));
        if (view is null && Program.Options.TryGetValue("mode", out var mode) && Enum.TryParse<Mode>(mode, ignoreCase: true, out var m)) SetMode(m, remember: false);
        if (view is null && Program.Options.TryGetValue("open", out var open) && long.TryParse(open, out var id)) OpenDetail(id);
    }

    public void Dispose()
    {
        Detail.Flush();
        _refreshTimer.Stop();
        _messageTimer.Stop();
        _app.Repo.Changed -= ScheduleRefresh;
        _app.SyncFinished -= OnSyncFinished;
        _app.Sync.RunningChanged -= OnSyncRunning;
        _window.RemoveHandler(KeyDownEvent, OnShortcut);
    }

    private void OnShortcut(object? sender, KeyEventArgs e)
    {
        if (_window.Dialogs.IsOpen) return;
        var ctrl = e.KeyModifiers == KeyModifiers.Control;
        Action? action = e.Key switch
        {
            Key.N when ctrl => () => { if (CurrentTag == "settings") Navigate("today"); QuickAdd.FocusInput(); },
            Key.F when ctrl => () => { _sidebar.IsVisible = true; Search.Focus(NavigationMethod.Tab); },
            Key.D1 when ctrl => () => Navigate("today"),
            Key.D2 when ctrl => () => Navigate("upcoming"),
            Key.D3 when ctrl => () => Navigate("calendar"),
            Key.D4 when ctrl => () => Navigate("all"),
            Key.D5 when ctrl => () => Navigate("favorites"),
            Key.F5 when e.KeyModifiers == KeyModifiers.None => () => _app.SyncNowAsync().Fire(),
            _ => null,
        };
        if (action is null)
        {
            // Escape first belongs to open menus and pickers, which are separate windows.
            if (e.Key == Key.Escape && DetailOpen) action = CloseDetail;
            else return;
        }
        e.Handled = true;
        action();
    }

    private void ScheduleRefresh() => Dispatcher.UIThread.Post(() => { _refreshTimer.Stop(); _refreshTimer.Start(); });
    private void OnSyncRunning(bool running) => Dispatcher.UIThread.Post(() => _syncing.IsVisible = running);

    private void OnSyncFinished(Exception? error) => Dispatcher.UIThread.Post(() =>
    {
        if (error is not null && _app.IsSignedIn) ShowMessage(AppServices.ErrorText(error));
    });

    // ---- refresh --------------------------------------------------------------------------

    internal void RefreshAll()
    {
        Vm.Refresh();
        RebuildNav();
        UpdateChrome();
        if (_mode == Mode.Kanban) Kanban.RefreshFromRepo();
        if (_mode == Mode.Calendar) Calendar.Refresh();
        Detail.RefreshFromRepo();
    }

    private void UpdateChrome()
    {
        var all = _app.Repo.Tasks();
        var pending = _app.Repo.PendingCount();
        ((TextBlock)_pending.Child!).Text = pending.ToString(CultureInfo.CurrentCulture);
        _pending.IsVisible = pending > 0;
        var last = _app.Settings.Current.LastSync;
        ToolTip.SetTip(_syncButton, last > 0 ? L.F("last_sync", L.Friendly(DateTimeOffset.FromUnixTimeMilliseconds(last))) : L.S("never_synced"));
        _settingsButton.Classes.Set("selected", CurrentTag == "settings");

        if (!ReferenceEquals(TaskList.ItemsSource, Vm.Rows)) TaskList.ItemsSource = Vm.Rows;
        _title.Text = Vm.Title;
        _subtitle.Text = Vm.Subtitle;
        _subtitle.IsVisible = Vm.Subtitle.Length > 0;

        var kind = Vm.Spec.Kind;
        var isProject = Vm.CurrentProject is { IsSavedFilter: false };
        var list = _mode == Mode.List;
        _modeBar.IsVisible = isProject;
        _showDone.IsVisible = isProject && list;
        _showDone.IsChecked = Vm.ShowDone;
        _sort.IsVisible = list && kind is not (ViewKind.Today or ViewKind.Upcoming or ViewKind.Calendar or ViewKind.Search);

        // Today: greeting card instead of the plain title
        _hero.IsVisible = kind == ViewKind.Today;
        _titlePanel.IsVisible = !_hero.IsVisible;
        if (_hero.IsVisible) UpdateHero(all);

        _weekStripScroller.IsVisible = kind == ViewKind.Upcoming;
        if (kind == ViewKind.Upcoming) BuildWeekStrip(all);

        TaskList.IsVisible = list;
        Kanban.IsVisible = _mode == Mode.Kanban;
        Calendar.IsVisible = _mode == Mode.Calendar;
        _empty.IsVisible = list && Vm.IsEmpty;
        (_emptyTitle.Text, _emptySubtitle.Text) = kind switch
        {
            ViewKind.Today => (L.S("empty_today_title"), L.S("empty_today_subtitle")),
            ViewKind.Upcoming when Vm.DayFilter is not null => (L.S("empty_day"), ""),
            ViewKind.Search => (L.S("search_empty"), ""),
            ViewKind.Project => (L.S("empty_project"), ""),
            _ => (L.S("empty_all_title"), L.S("empty_all_subtitle")),
        };
    }

    private void UpdateHero(List<TaskItem> all)
    {
        var overdue = TaskFilters.Overdue(all).Count;
        var dueToday = TaskFilters.DueToday(all).Count;
        var week = TaskFilters.ByDay(all, 7).Sum(d => d.Tasks.Count);
        var greeting = L.S(DateTime.Now.Hour switch { >= 5 and <= 10 => "greeting_morning", >= 11 and <= 17 => "greeting_day", _ => "greeting_evening" });
        var name = _app.Settings.Session is { } s
            ? (string.IsNullOrWhiteSpace(s.DisplayName) ? s.Username : s.DisplayName).Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? ""
            : "";
        _heroGreeting.Text = name.Length > 0 ? $"{greeting}, {name}" : greeting;
        _heroDate.Text = L.LongDate(DateOnly.FromDateTime(DateTime.Now));
        _heroSummary.Text = L.Plural("today_summary", dueToday) + (overdue > 0 ? " · " + L.Plural("overdue_summary", overdue) : "") + $" · {L.S("win_this_week")}: {week}";
        _heroCount.Text = (dueToday + overdue).ToString(CultureInfo.CurrentCulture);
        _moveOverdue.IsVisible = overdue > 0;
    }

    private void BuildWeekStrip(List<TaskItem> all)
    {
        var days = TaskFilters.ByDay(all, 14);
        var signature = $"{DateTime.Now.Date}|{Vm.DayFilter}|" + string.Join(",", days.Select(d => d.Tasks.Count));
        if (signature == _stripSignature) return;
        _stripSignature = signature;

        _weekStrip.Children.Clear();
        ToggleButton Chip(Control content, bool selected, DateOnly? target, double width)
        {
            var chip = new ToggleButton { Content = content, IsChecked = selected, Width = width, Height = 64, Padding = new Thickness(2, 4), HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
            chip.Click += (_, _) =>
            {
                Vm.DayFilter = target;
                Vm.Refresh();
                UpdateChrome();
            };
            _weekStrip.Children.Add(chip);
            return chip;
        }
        Chip(new TextBlock { Text = L.S("win_all_days"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, FontSize = 12 }, Vm.DayFilter is null, null, 72);
        var c = CultureInfo.CurrentCulture;
        foreach (var (day, tasks) in days)
        {
            var selected = Vm.DayFilter == day;
            var weekday = new TextBlock { Text = day.ToDateTime(TimeOnly.MinValue).ToString("ddd", c), FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center };
            if (day == DateOnly.FromDateTime(DateTime.Now) && !selected) weekday.Foreground = Palette.Accent;
            var dot = Ui.Dot(tasks.Count == 0 ? Brushes.Transparent : selected ? Brushes.White : Palette.Accent, 6);
            dot.Margin = new Thickness(0, 3, 0, 0);
            var number = new TextBlock { Text = day.Day.ToString(c), FontSize = 17, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
            Chip(Ui.Col(0, weekday, number, dot), selected, selected ? null : day, 52).Tip(L.DayHeader(day) + (tasks.Count > 0 ? $" · {tasks.Count}" : ""));
        }
    }

    // ---- navigation -----------------------------------------------------------------------

    private static Button SideButton(string icon, string text, Action click, Control? badge = null)
    {
        var b = new Button
        {
            Content = Ui.Columns("Auto,*,Auto", 10, new Icon(icon, 18), Ui.Text(text), badge ?? new Panel()),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 7),
        }.Cls("flat");
        AutomationProperties.SetName(b, text);
        b.Click += (_, _) => click();
        return b;
    }

    private Control NavItem(NavEntry e)
    {
        if (e.IsHeader)
        {
            var header = Ui.Text(e.Text, "caption", "strong");
            header.Margin = new Thickness(0, 12, 0, 4);
            return header;
        }
        Control symbol = e.Color is not null
            ? new Panel { Width = 18, Children = { Ui.Dot(Palette.Brush(e.Color) ?? Palette.Secondary, 11) } }
            : new Icon(e.Icon, 18);
        var text = Ui.Text(e.Text);
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        var count = new Border { Child = new TextBlock { Text = e.Count.ToString(CultureInfo.CurrentCulture) }, IsVisible = e.Count > 0 }.Cls("badge");
        count.Classes.Set("accent", e.Tag == "today");
        var expander = Ui.IconButton(e.Expanded ? "chevron_down" : "chevron_right", L.S(e.Expanded ? "collapse" : "expand"), () => ToggleExpanded(e.Tag), 13);
        expander.Padding = new Thickness(4);
        expander.IsVisible = e.HasChildren;
        var row = Ui.Columns("Auto,*,Auto,Auto", 10, symbol, text, count, expander);
        row.Margin = new Thickness(e.Level * 16, 0, 0, 0);
        row.Height = 34;
        return row;
    }

    private void ToggleExpanded(string tag)
    {
        if (!_collapsed.Remove(tag)) _collapsed.Add(tag);
        RebuildNav();
    }

    /// <summary>Views, projects (as a tree), saved filters and labels.</summary>
    private void RebuildNav()
    {
        var projects = _app.Repo.Projects();
        var tasks = _app.Repo.Tasks();
        var counts = TaskFilters.Open(tasks).GroupBy(t => t.ProjectId).ToDictionary(g => g.Key, g => g.Count());
        var entries = new List<NavEntry>
        {
            new("today", L.S("tab_today"), "calendar_day", Count: TaskFilters.Overdue(tasks).Count + TaskFilters.DueToday(tasks).Count),
            new("upcoming", L.S("tab_upcoming"), "calendar_agenda"),
            new("calendar", L.S("win_calendar"), "calendar_month"),
            new("all", L.S("list_all"), "apps_list"),
            new("favorites", L.S("list_favorites"), "star"),
            new("", L.S("tab_projects")),
        };

        var real = projects.Where(p => p.Id > 0).ToList();
        var ids = real.Select(p => p.Id).ToHashSet();
        var children = real.ToLookup(p => ids.Contains(p.ParentId) ? p.ParentId : 0);
        void Add(long parent, int level)
        {
            foreach (var p in children[parent].OrderBy(p => p.Position).ThenBy(p => p.Title))
            {
                var tag = "p:" + p.Id;
                var expanded = !_collapsed.Contains(tag);
                entries.Add(new NavEntry(tag, p.Title, Color: p.HexColor, Count: counts.GetValueOrDefault(p.Id), Level: level, HasChildren: children[p.Id].Any(), Expanded: expanded));
                if (expanded && level < 12) Add(p.Id, level + 1);
            }
        }
        Add(0, 0);

        var filters = projects.Where(p => p.IsSavedFilter).ToList();
        if (filters.Count > 0) entries.Add(new("", L.S("saved_filters")));
        entries.AddRange(filters.Select(f => new NavEntry("p:" + f.Id, f.Title, "filter")));
        var labels = _app.Repo.Labels();
        if (labels.Count > 0)
        {
            var expanded = !_collapsed.Contains("labels");
            entries.Add(new("labels", L.S("labels"), "tag", HasChildren: true, Expanded: expanded));
            if (expanded) entries.AddRange(labels.OrderBy(l => l.Title).Select(l => new NavEntry("l:" + l.Id, l.Title, Color: l.HexColor, Level: 1)));
        }

        if (entries.SequenceEqual(NavEntries)) return;
        NavEntries = entries;
        _suppress = true;
        var offset = _nav.Scroll?.Offset;
        _nav.ItemsSource = entries;
        SelectNav();
        if (offset is { } o) Dispatcher.UIThread.Post(() => { if (_nav.Scroll is { } s) s.Offset = o; }, DispatcherPriority.Loaded);
        _suppress = false;
    }

    private void SelectNav()
    {
        var before = _suppress;
        _suppress = true;
        _nav.SelectedItem = NavEntries.FirstOrDefault(e => !e.IsHeader && e.Tag == CurrentTag);
        _suppress = before;
    }

    internal void Navigate(string tag)
    {
        if (tag == "labels")
        {
            ToggleExpanded(tag); // only a group
            SelectNav();
            return;
        }
        long Id() => long.TryParse(tag[2..], CultureInfo.InvariantCulture, out var id) ? id : 0;
        var spec = tag switch
        {
            "upcoming" => new ViewSpec(ViewKind.Upcoming),
            "calendar" => new ViewSpec(ViewKind.Calendar),
            "all" => new ViewSpec(ViewKind.All),
            "favorites" => new ViewSpec(ViewKind.Favorites),
            _ when tag.StartsWith("p:") && _app.Repo.GetProject(Id()) is not null => new ViewSpec(ViewKind.Project, Id()),
            _ when tag.StartsWith("l:") => new ViewSpec(ViewKind.Label, Id()),
            _ => new ViewSpec(ViewKind.Today),
        };
        CurrentTag = tag == "settings" ? tag : spec.Kind == ViewKind.Today ? "today" : tag;
        CloseDetail();
        ShowSettings(CurrentTag == "settings");
        SelectNav();
        if (!string.IsNullOrEmpty(Search.Text))
        {
            _suppress = true;
            Search.Text = "";
            Dispatcher.UIThread.Post(() => _suppress = false); // TextChanged is raised later
        }
        if (CurrentTag == "settings") UpdateChrome();
        else Show(spec);
    }

    private void ShowSettings(bool show)
    {
        _settings.Content = show ? new SettingsView(_window) : null;
        _settings.IsVisible = show;
        _listArea.IsVisible = !show;
    }

    private void Show(ViewSpec spec)
    {
        Vm.Show(spec);
        QuickAdd.ProjectId = spec.Kind == ViewKind.Project && spec.Id > 0 ? spec.Id : 0;
        QuickAdd.IsVisible = spec is not { Kind: ViewKind.Project, Id: < 0 };

        // Every project remembers whether it was last shown as list, board or calendar.
        var mode = spec.Kind == ViewKind.Calendar ? Mode.Calendar : Mode.List;
        if (Vm.CurrentProject is { IsSavedFilter: false } project)
            mode = _app.Settings.Current.ProjectViews.GetValueOrDefault(project.Id.ToString(CultureInfo.InvariantCulture)) switch
            {
                "kanban" => Mode.Kanban,
                "calendar" => Mode.Calendar,
                _ => Mode.List,
            };
        SetMode(mode, remember: false);
    }

    private void SetMode(Mode mode, bool remember)
    {
        _mode = mode;
        SyncModeButtons();
        var project = Vm.CurrentProject is { IsSavedFilter: false } p ? p : null;
        if (remember && project is not null)
            _app.Settings.Update(s => s.ProjectViews[project.Id.ToString(CultureInfo.InvariantCulture)] = mode.ToString().ToLowerInvariant());
        UpdateChrome();
        if (mode == Mode.Kanban && project is not null) Kanban.LoadAsync(project).Fire();
        else if (mode == Mode.Calendar) Calendar.Show(project?.Id ?? 0);
    }

    internal void SetMode(string mode) => SetMode(Enum.Parse<Mode>(mode, ignoreCase: true), remember: true);

    private void SyncModeButtons()
    {
        _modeList.IsChecked = _mode == Mode.List;
        _modeKanban.IsChecked = _mode == Mode.Kanban;
        _modeCalendar.IsChecked = _mode == Mode.Calendar;
    }

    private void SearchChanged()
    {
        if (_suppress) return;
        var query = Search.Text ?? "";
        if (string.IsNullOrWhiteSpace(query))
        {
            if (CurrentTag == "search") Navigate("today");
            return;
        }
        CurrentTag = "search";
        SelectNav();
        ShowSettings(false);
        Show(new ViewSpec(ViewKind.Search, Query: query));
    }

    // ---- details --------------------------------------------------------------------------

    /// <summary>Opens a task from a notification.</summary>
    public void OpenTask(long id)
    {
        if (CurrentTag == "settings") Navigate("today");
        OpenDetail(id);
    }

    internal void OpenDetail(long id)
    {
        Detail.Show(id);
        _detailBorder.IsVisible = true;
        FitColumns();
    }

    internal void CloseDetail()
    {
        Detail.Flush();
        _detailBorder.IsVisible = false;
        TaskList.SelectedItem = null;
        FitColumns();
    }

    /// <summary>Narrow windows show the navigation or the details, not both.</summary>
    private void FitColumns() => _sidebar.IsVisible = !DetailOpen || Bounds.Width <= 0 || Bounds.Width >= 1000;

    // ---- list interaction -----------------------------------------------------------------

    internal void ToggleDone(TaskRow row)
    {
        Detail.Flush();
        var before = _app.Repo.Get(row.Id) ?? row.Task;
        // Done tasks of a project come from the server and may not be in the local store yet.
        if (_app.Repo.Get(before.Id) is null) _app.Repo.ApplyServerTask(before);
        _app.Repo.SetDone(before.Id, !before.Done);
        if (before.Done) return;
        ShowMessage(L.F(before.IsRepeating ? "task_done_repeat" : "task_done", before.Title), () => Undo(before));
        _app.Sounds.TaskDone();
    }

    /// <summary>Restores the old content; the id may have changed by a sync since then.</summary>
    private void Undo(TaskItem before)
    {
        var id = _app.Repo.Resolve(before.Id);
        _app.Repo.Update(before with { Id = id, Raw = _app.Repo.Get(id)?.Raw ?? before.Raw });
    }

    private void Reschedule(TaskRow row, int days)
    {
        var before = row.Task;
        _app.Repo.Reschedule(before.Id, DateOnly.FromDateTime(DateTime.Now).AddDays(days));
        ShowMessage(L.S("task_rescheduled"), () => Undo(before));
    }

    private void Delete(TaskRow row)
    {
        var before = row.Task;
        if (Detail.TaskId == before.Id) CloseDetail();
        _app.Repo.Delete(before.Id);
        ShowMessage(L.S("task_deleted"), () => _app.Repo.Restore(before));
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (TaskList.SelectedItem is not TaskRow row || e.KeyModifiers != KeyModifiers.None) return;
        if (e.Key == Key.Space) ToggleDone(row);
        else if (e.Key == Key.Delete) Delete(row);
        else return;
        e.Handled = true;
    }

    /// <summary>Right click, press and hold, Shift+F10 or the menu key on a task row.</summary>
    private void OnRowContext(object? sender, ContextRequestedEventArgs e)
    {
        var container = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true);
        if (container is null || TaskList.ItemFromContainer(container) is not TaskRow row) return;
        e.Handled = true;
        var menu = new MenuFlyout();
        menu.Items.Add(Ui.Item(L.S("action_done"), "checkmark", () => ToggleDone(row)));
        menu.Items.Add(Ui.Item(L.S("tab_today"), "calendar_day", () => Reschedule(row, 0)));
        menu.Items.Add(Ui.Item(L.S("tomorrow"), "calendar_agenda", () => Reschedule(row, 1)));
        menu.Items.Add(Ui.Item(L.S("favorite"), row.Task.IsFavorite ? "star_filled" : "star", () => _app.Repo.ToggleFavorite(row.Id)));
        menu.Items.Add(new Separator());
        menu.Items.Add(Ui.Item(L.S("delete"), "delete", () => Delete(row)));
        menu.ShowAt(container, showAtPointer: e.TryGetPosition(container, out _));
    }

    private void MoveOverdue()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        foreach (var t in TaskFilters.Overdue(_app.Repo.Tasks())) _app.Repo.Reschedule(t.Id, today);
    }

    private async Task ShowDoneAsync()
    {
        Vm.ShowDone = _showDone.IsChecked == true;
        Vm.Refresh();
        UpdateChrome();
        if (Vm.ShowDone) await Vm.LoadRemoteAsync();
        UpdateChrome();
    }

    internal void ShowMessage(string message, Action? undo = null)
    {
        _undo = undo;
        _messageText.Text = message;
        _undoButton.IsVisible = undo is not null;
        _message.IsVisible = true;
        _messageTimer.Stop();
        _messageTimer.Start();
    }

    private void HideMessage()
    {
        _messageTimer.Stop();
        _message.IsVisible = false;
        _undo = null;
    }

    // ---- projects -------------------------------------------------------------------------

    private void OnNavContext(object? sender, ContextRequestedEventArgs e)
    {
        var container = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true);
        if (container is null || _nav.ItemFromContainer(container) is not NavEntry entry || !entry.Tag.StartsWith("p:")) return;
        if (!long.TryParse(entry.Tag[2..], CultureInfo.InvariantCulture, out var id) || id <= 0 || _app.Repo.GetProject(id) is not { } project) return;
        e.Handled = true;
        var menu = new MenuFlyout();
        menu.Items.Add(Ui.Item(L.S("win_open"), "open", () => Navigate(entry.Tag)));
        menu.Items.Add(Ui.Item(L.S(project.IsFavorite ? "project_favorite_remove" : "project_favorite_add"), project.IsFavorite ? "star_filled" : "star",
            () => UpdateProjectAsync(project, null, b => b["is_favorite"] = !project.IsFavorite).Fire()));
        menu.Items.Add(Ui.Item(L.S("project_edit"), "edit", () => EditProjectAsync(project).Fire()));
        menu.Items.Add(Ui.Item(L.S("project_archive"), "archive", () => UpdateProjectAsync(project, L.S("project_archived"), b => b["is_archived"] = true).Fire()));
        menu.Items.Add(new Separator());
        menu.Items.Add(Ui.Item(L.S("delete"), "delete", () => DeleteProjectAsync(project).Fire()));
        menu.ShowAt(container, showAtPointer: e.TryGetPosition(container, out _));
    }

    private async Task UpdateProjectAsync(Project project, string? doneMessage, Action<JsonObject> change)
    {
        if (_app.Client() is not { } api) return;
        try
        {
            var updated = await api.UpdateProjectAsync(project.Id, change);
            var mapped = Mapping.ToProject(updated);
            // The update response carries no views – keep the known ones.
            if (updated.Views is null) mapped = mapped with { ListViewId = project.ListViewId, KanbanViewId = project.KanbanViewId, DoneBucketId = project.DoneBucketId };
            if (mapped.IsArchived) RemoveProjectLocally(project.Id);
            else _app.Repo.AddProject(mapped);
            if (doneMessage is not null) ShowMessage(doneMessage);
        }
        catch (Exception ex) { ShowMessage(AppServices.ErrorText(ex)); }
    }

    private void RemoveProjectLocally(long id)
    {
        var shown = Vm.CurrentProject?.Id;
        var removed = _app.Repo.RemoveProject(id);
        if (shown is { } s && removed.Contains(s)) Navigate("today");
    }

    private async Task EditProjectAsync(Project project)
    {
        var title = new TextBox { Text = project.Title };
        var color = project.HexColor.TrimStart('#');
        var form = Ui.Col(12, Ui.Field(L.S("title"), title), Ui.Field(L.S("color"), Ui.Swatches(color, allowNone: true, hex => color = hex)));
        if (await _window.Dialogs.PromptAsync(L.S("project_edit"), form, title, L.S("save")) is not { } name) return;
        await UpdateProjectAsync(project, L.S("project_saved"), b =>
        {
            b["title"] = name;
            b["hex_color"] = color;
        });
    }

    private async Task DeleteProjectAsync(Project project)
    {
        if (!await _window.Dialogs.ConfirmAsync(L.S("project_delete_title"), L.F("project_delete_text", project.Title), L.S("delete"))) return;
        if (_app.Client() is not { } api) return;
        try
        {
            await api.DeleteProjectAsync(project.Id);
            RemoveProjectLocally(project.Id);
            ShowMessage(L.S("project_deleted"));
        }
        catch (Exception ex) { ShowMessage(AppServices.ErrorText(ex)); }
    }

    private async Task NewProjectAsync()
    {
        var title = new TextBox();
        var color = "";
        var projects = _app.Repo.Projects().Where(p => p.Id > 0).OrderBy(p => p.Position).ToList();
        var parent = new ComboBox { ItemsSource = projects.Select(p => p.Title).Prepend(L.S("no_parent_project")).ToList(), SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        var form = Ui.Col(12, Ui.Field(L.S("title"), title), parent, Ui.Field(L.S("color"), Ui.Swatches("", allowNone: true, hex => color = hex)));
        if (await _window.Dialogs.PromptAsync(L.S("new_project"), form, title, L.S("create")) is not { } name) return;
        if (_app.Client() is not { } api) return;
        try
        {
            var created = await api.CreateProjectAsync(new ProjectCreate
            {
                Title = name, HexColor = color, ParentProjectId = parent.SelectedIndex > 0 ? projects[parent.SelectedIndex - 1].Id : 0,
            });
            created.Views = await api.ProjectViewsAsync(created.Id);
            _app.Repo.AddProject(Mapping.ToProject(created));
            RebuildNav();
            Navigate("p:" + created.Id);
        }
        catch (Exception ex) { ShowMessage(AppServices.ErrorText(ex)); }
    }
}
