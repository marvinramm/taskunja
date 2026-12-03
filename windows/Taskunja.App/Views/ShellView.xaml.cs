using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;
using Taskunja.Core;
using Taskunja.Core.Api;
using Taskunja.Core.Logic;
using Windows.System;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace Taskunja.App.Views;

public sealed partial class ShellView : UserControl
{
    private readonly AppServices _app = AppServices.Instance;
    public TasksViewModel Vm { get; } = new();
    private readonly DispatcherQueueTimer _refreshTimer;
    private readonly List<object> _dynamicNavItems = [];
    private string _navSignature = "";
    private Action? _undo;
    private bool _suppressSelection;
    private TaskRow? _menuRow;

    private enum Mode { List, Kanban, Calendar }
    private Mode _mode = Mode.List;
    /// <summary>--mode=list|kanban|calendar: view of the first project shown (demo/screenshots).</summary>
    private string? _startMode = Program.Options.GetValueOrDefault("mode");

    public ShellView()
    {
        InitializeComponent();
        _refreshTimer = DispatcherQueue.CreateTimer();
        _refreshTimer.Interval = TimeSpan.FromMilliseconds(80);
        _refreshTimer.IsRepeating = false;
        _refreshTimer.Tick += (_, _) => RefreshAll();

        // Coalesce bursts of repository changes into one UI refresh.
        _app.Repo.Changed += ScheduleRefresh;
        _app.SyncFinished += OnSyncFinished;
        Unloaded += (_, _) =>
        {
            _app.Repo.Changed -= ScheduleRefresh;
            _app.SyncFinished -= OnSyncFinished;
        };

        QuickAdd.Created += id => ShowUndo(L.S("task_created"), null);
        Detail.CloseRequested += CloseDetail;
        Detail.Deleted += task => ShowUndo(L.S("task_deleted"), () => _app.Repo.Restore(task));
        Settings.LoggedOut += () => App.Current!.Window!.ShowContent();
        Kanban.TaskInvoked += OpenDetail;
        CalendarBoard.TaskInvoked += OpenDetail;
        CalendarBoard.Rescheduled += (message, undo) => ShowUndo(message, undo);
        CalendarBoard.Created += _ => ShowUndo(L.S("task_created"), null);

        // Window wide shortcuts: without this WinUI shows "Ctrl+N" as a tooltip wherever the mouse rests.
        KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        AddAccelerator(VirtualKey.N, VirtualKeyModifiers.Control, () => QuickAdd.FocusInput());
        AddAccelerator(VirtualKey.F, VirtualKeyModifiers.Control, () => SearchBox.Focus(FocusState.Keyboard));
        AddAccelerator(VirtualKey.F5, VirtualKeyModifiers.None, () => _ = _app.SyncNowAsync());
        AddAccelerator(VirtualKey.Number1, VirtualKeyModifiers.Control, () => Nav.SelectedItem = TodayItem);
        AddAccelerator(VirtualKey.Number2, VirtualKeyModifiers.Control, () => Nav.SelectedItem = UpcomingItem);
        AddAccelerator(VirtualKey.Number3, VirtualKeyModifiers.Control, () => Nav.SelectedItem = CalendarItem);
        AddAccelerator(VirtualKey.Number4, VirtualKeyModifiers.Control, () => Nav.SelectedItem = AllItem);
        AddAccelerator(VirtualKey.Number5, VirtualKeyModifiers.Control, () => Nav.SelectedItem = FavoritesItem);
        AddAccelerator(VirtualKey.Escape, VirtualKeyModifiers.None, CloseDetail);

        Loaded += (_, _) =>
        {
            // WinUI labels this item in the system language; use the app language instead.
            if (Nav.SettingsItem is NavigationViewItem settingsItem) settingsItem.Content = L.S("settings");
            RebuildNav();
            // Optional start view (--view=upcoming|all|favorites|p:ID|l:ID|settings, --open=ID)
            var view = Program.Options.GetValueOrDefault("view", "today");
            if (view == "settings") Nav.SelectedItem = Nav.SettingsItem;
            else Nav.SelectedItem = FindNav(Nav.MenuItems, view) ?? TodayItem;
            if (Program.Options.TryGetValue("open", out var open) && long.TryParse(open, out var id)) OpenDetail(id);
            TaskList.Focus(FocusState.Programmatic); // no keyboard focus ring on the menu button at start
        };
    }

    private void AddAccelerator(VirtualKey key, VirtualKeyModifiers modifiers, Action action)
    {
        var acc = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
        acc.Invoked += (_, e) => { action(); e.Handled = true; };
        KeyboardAccelerators.Add(acc);
    }

    private void ScheduleRefresh() => DispatcherQueue.TryEnqueue(() => { _refreshTimer.Stop(); _refreshTimer.Start(); });

    private void OnSyncFinished(Exception? error) => DispatcherQueue.TryEnqueue(() =>
    {
        if (error is not null && _app.IsSignedIn)
        {
            UndoBar.Severity = InfoBarSeverity.Warning;
            UndoBar.Message = AppServices.ErrorText(error);
            UndoBar.ActionButton.Visibility = Visibility.Collapsed;
            UndoBar.IsOpen = true;
        }
    });

    // ---- refresh --------------------------------------------------------------------------

    private void RefreshAll()
    {
        Vm.Refresh();
        RebuildNav();
        UpdateChrome();
        if (Kanban.Visibility == Visibility.Visible) Kanban.RefreshFromRepo();
        if (CalendarBoard.Visibility == Visibility.Visible) CalendarBoard.Refresh();
        Detail.RefreshFromRepo();
    }

    private void UpdateChrome()
    {
        var all = _app.Repo.Tasks();
        var todayCount = TaskFilters.Overdue(all).Count + TaskFilters.DueToday(all).Count;
        TodayBadge.Value = todayCount;
        TodayBadge.Visibility = todayCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        var pending = _app.Repo.PendingCount();
        PendingBadge.Value = pending;
        PendingBadge.Visibility = pending > 0 ? Visibility.Visible : Visibility.Collapsed;
        var last = _app.Settings.Current.LastSync;
        ToolTipService.SetToolTip(SyncItem, last > 0 ? L.F("last_sync", L.Friendly(DateTimeOffset.FromUnixTimeMilliseconds(last))) : L.S("never_synced"));

        var kind = Vm.Spec.Kind;
        var project = Vm.CurrentProject;
        var isProject = project is { IsSavedFilter: false };
        ModeBar.Visibility = isProject ? Visibility.Visible : Visibility.Collapsed;
        ShowDoneToggle.Visibility = isProject && _mode == Mode.List ? Visibility.Visible : Visibility.Collapsed;
        SortButton.Visibility = kind is ViewKind.Today or ViewKind.Upcoming or ViewKind.Calendar || _mode != Mode.List ? Visibility.Collapsed : Visibility.Visible;

        // Today: greeting card instead of the plain title
        var today = kind == ViewKind.Today;
        Hero.Visibility = today ? Visibility.Visible : Visibility.Collapsed;
        TitlePanel.Visibility = today ? Visibility.Collapsed : Visibility.Visible;
        if (today) UpdateHero(all);

        // Upcoming: week strip
        WeekStripScroller.Visibility = kind == ViewKind.Upcoming ? Visibility.Visible : Visibility.Collapsed;
        if (kind == ViewKind.Upcoming) BuildWeekStrip(all);

        var list = _mode == Mode.List;
        TaskList.Visibility = list ? Visibility.Visible : Visibility.Collapsed;
        Kanban.Visibility = _mode == Mode.Kanban ? Visibility.Visible : Visibility.Collapsed;
        CalendarBoard.Visibility = _mode == Mode.Calendar ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Visibility = list && Vm.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        (EmptyTitle.Text, EmptySubtitle.Text) = kind switch
        {
            ViewKind.Today => (L.S("empty_today_title"), L.S("empty_today_subtitle")),
            ViewKind.Upcoming when Vm.DayFilter is not null => (L.S("empty_day"), ""),
            ViewKind.Search => (L.S("search_empty"), ""),
            ViewKind.Project => (L.S("empty_project"), ""),
            _ => (L.S("empty_all_title"), L.S("empty_all_subtitle")),
        };
    }

    private static IconElement Dot(string hex) => new FontIcon
    {
        Glyph = "●",
        FontFamily = new FontFamily("Segoe UI"),
        FontSize = 20,
        Foreground = Palette.Brush(hex) ?? Palette.Secondary,
    };

    /// <summary>Projects (as a tree), saved filters and labels in the navigation pane.</summary>
    private void RebuildNav()
    {
        var projects = _app.Repo.Projects();
        var labels = _app.Repo.Labels();
        var counts = TaskFilters.Open(_app.Repo.Tasks()).GroupBy(t => t.ProjectId).ToDictionary(g => g.Key, g => g.Count());
        var signature = string.Join("|", projects.Select(p => $"{p.Id}:{p.Title}:{p.HexColor}:{p.ParentId}:{counts.GetValueOrDefault(p.Id)}"))
            + "#" + string.Join("|", labels.Select(l => $"{l.Id}:{l.Title}:{l.HexColor}"));
        if (signature == _navSignature) return;
        _navSignature = signature;

        var selectedTag = (Nav.SelectedItem as NavigationViewItem)?.Tag as string;
        _suppressSelection = true;
        foreach (var item in _dynamicNavItems) Nav.MenuItems.Remove(item);
        _dynamicNavItems.Clear();

        var real = projects.Where(p => p.Id > 0).ToList();
        var ids = real.Select(p => p.Id).ToHashSet();
        var byParent = real.GroupBy(p => ids.Contains(p.ParentId) ? p.ParentId : 0).ToDictionary(g => g.Key, g => g.OrderBy(p => p.Position).ThenBy(p => p.Title).ToList());
        NavigationViewItem Build(Project p)
        {
            var item = new NavigationViewItem { Content = p.Title, Tag = "p:" + p.Id, Icon = Dot(p.HexColor) };
            if (counts.GetValueOrDefault(p.Id) is var c and > 0) item.InfoBadge = new InfoBadge { Value = c, Style = (Style)Application.Current.Resources["AttentionValueInfoBadgeStyle"], Opacity = 0.75 };
            foreach (var child in byParent.GetValueOrDefault(p.Id) ?? []) item.MenuItems.Add(Build(child));
            return item;
        }

        var index = Nav.MenuItems.IndexOf(ProjectsHeader) + 1;
        void Add(object item) { Nav.MenuItems.Insert(index++, item); _dynamicNavItems.Add(item); }
        foreach (var p in byParent.GetValueOrDefault(0) ?? []) Add(Build(p));

        var filters = projects.Where(p => p.IsSavedFilter).ToList();
        if (filters.Count > 0)
        {
            Add(new NavigationViewItemHeader { Content = L.S("saved_filters") });
            foreach (var f in filters) Add(new NavigationViewItem { Content = f.Title, Tag = "p:" + f.Id, Icon = new FontIcon { Glyph = "" } });
        }
        if (labels.Count > 0)
        {
            var labelsItem = new NavigationViewItem { Content = L.S("labels"), Icon = new FontIcon { Glyph = "" }, SelectsOnInvoked = false };
            foreach (var l in labels) labelsItem.MenuItems.Add(new NavigationViewItem { Content = l.Title, Tag = "l:" + l.Id, Icon = Dot(l.HexColor) });
            Add(labelsItem);
        }

        // Keep the current selection
        if (selectedTag is not null && FindNav(Nav.MenuItems, selectedTag) is { } again) Nav.SelectedItem = again;
        _suppressSelection = false;
    }

    private static NavigationViewItem? FindNav(IList<object> items, string tag)
    {
        foreach (var o in items)
        {
            if (o is not NavigationViewItem n) continue;
            if (n.Tag as string == tag) return n;
            if (FindNav(n.MenuItems, tag) is { } child) return child;
        }
        return null;
    }

    // ---- navigation -----------------------------------------------------------------------

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_suppressSelection) return;
        if (args.IsSettingsSelected)
        {
            CloseDetail();
            ShowSettings(true);
            Settings.Refresh();
            return;
        }
        ShowSettings(false);
        if (args.SelectedItem is not NavigationViewItem { Tag: string tag }) return;
        var spec = tag switch
        {
            "today" => new ViewSpec(ViewKind.Today),
            "upcoming" => new ViewSpec(ViewKind.Upcoming),
            "all" => new ViewSpec(ViewKind.All),
            "favorites" => new ViewSpec(ViewKind.Favorites),
            "calendar" => new ViewSpec(ViewKind.Calendar),
            _ when tag.StartsWith("p:") => new ViewSpec(ViewKind.Project, long.Parse(tag[2..])),
            _ when tag.StartsWith("l:") => new ViewSpec(ViewKind.Label, long.Parse(tag[2..])),
            _ => null,
        };
        if (spec is null) return;
        Show(spec);
    }

    private void ShowSettings(bool show)
    {
        Settings.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ListArea.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        DetailBorder.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Show(ViewSpec spec)
    {
        ShowDoneToggle.IsChecked = false;
        Vm.Show(spec);
        QuickAdd.ProjectId = spec.Kind == ViewKind.Project && spec.Id > 0 ? spec.Id : 0;
        QuickAdd.Visibility = spec.Kind == ViewKind.Project && spec.Id < 0 ? Visibility.Collapsed : Visibility.Visible;

        // Every project remembers whether it was last shown as list, board or calendar.
        var project = Vm.CurrentProject;
        var mode = spec.Kind == ViewKind.Calendar ? Mode.Calendar : Mode.List;
        if (project is { IsSavedFilter: false })
        {
            var saved = _startMode ?? _app.Settings.Current.ProjectViews.GetValueOrDefault(project.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            _startMode = null;
            mode = saved switch
            {
                "kanban" => Mode.Kanban,
                "calendar" => Mode.Calendar,
                _ => Mode.List,
            };
        }
        SetMode(mode, remember: false);
    }

    private void SetMode(Mode mode, bool remember)
    {
        _mode = mode;
        SyncModeButtons();

        var project = Vm.CurrentProject;
        if (remember && project is { IsSavedFilter: false })
        {
            var value = mode switch { Mode.Kanban => "kanban", Mode.Calendar => "calendar", _ => "list" };
            _app.Settings.Update(s => s.ProjectViews[project.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)] = value);
        }
        UpdateChrome();
        if (mode == Mode.Kanban && project is not null) _ = Kanban.LoadAsync(project);
        else if (mode == Mode.Calendar) CalendarBoard.Show(project is { IsSavedFilter: false } ? project.Id : 0);
    }

    private void SyncModeButtons()
    {
        ModeList.IsChecked = _mode == Mode.List;
        ModeKanban.IsChecked = _mode == Mode.Kanban;
        ModeCalendar.IsChecked = _mode == Mode.Calendar;
    }

    private void Mode_Click(object sender, RoutedEventArgs e)
    {
        var mode = sender == ModeKanban ? Mode.Kanban : sender == ModeCalendar ? Mode.Calendar : Mode.List;
        if (mode != _mode) SetMode(mode, remember: true);
        else SyncModeButtons(); // clicking the active button keeps it checked
    }

    // ---- Today card and Upcoming week strip -----------------------------------------------

    private void UpdateHero(List<TaskItem> all)
    {
        var overdue = TaskFilters.Overdue(all).Count;
        var dueToday = TaskFilters.DueToday(all).Count;
        var week = TaskFilters.ByDay(all, 7).Sum(d => d.Tasks.Count);
        var greeting = L.S(DateTime.Now.Hour switch { >= 5 and <= 10 => "greeting_morning", >= 11 and <= 17 => "greeting_day", _ => "greeting_evening" });
        var name = _app.Settings.Session is { } session
            ? (string.IsNullOrWhiteSpace(session.DisplayName) ? session.Username : session.DisplayName).Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? ""
            : "";
        HeroGreeting.Text = name.Length > 0 ? $"{greeting}, {name}" : greeting;
        HeroDate.Text = L.LongDate(DateOnly.FromDateTime(DateTime.Now));
        HeroSummary.Text = L.Plural("today_summary", dueToday)
            + (overdue > 0 ? " · " + L.Plural("overdue_summary", overdue) : "")
            + $" · {L.S("win_this_week")}: {week}";
        HeroCount.Text = (dueToday + overdue).ToString(System.Globalization.CultureInfo.CurrentCulture);
        MoveOverdueButton.Visibility = overdue > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private string _stripSignature = "";

    private void BuildWeekStrip(List<TaskItem> all)
    {
        var days = TaskFilters.ByDay(all, 14);
        var signature = $"{DateTime.Now.Date}|{Vm.DayFilter}|{Palette.Dark}|" + string.Join(",", days.Select(d => d.Tasks.Count));
        if (signature == _stripSignature) return;
        _stripSignature = signature;

        WeekStrip.Children.Clear();
        var c = System.Globalization.CultureInfo.CurrentCulture;
        var allChip = new ToggleButton
        {
            IsChecked = Vm.DayFilter is null,
            MinWidth = 56, Height = 64, Padding = new Thickness(10, 4, 10, 4), VerticalAlignment = VerticalAlignment.Stretch,
            Content = new TextBlock { Text = L.S("win_all_days"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, FontSize = 12, MaxWidth = 70 },
        };
        allChip.Click += (_, _) => FilterDay(null);
        WeekStrip.Children.Add(allChip);

        var today = DateOnly.FromDateTime(DateTime.Now);
        foreach (var (day, tasks) in days)
        {
            var selected = Vm.DayFilter == day;
            var panel = new StackPanel { Spacing = 1, HorizontalAlignment = HorizontalAlignment.Center };
            var weekday = new TextBlock
            {
                Text = day.ToDateTime(TimeOnly.MinValue).ToString("ddd", c),
                FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center,
                Opacity = selected ? 1 : 0.8,
            };
            if (day == today && !selected) weekday.Foreground = Palette.Accent;
            panel.Children.Add(weekday);
            panel.Children.Add(new TextBlock { Text = day.Day.ToString(c), FontSize = 17, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
            panel.Children.Add(new Ellipse
            {
                Width = 6, Height = 6, Margin = new Thickness(0, 2, 0, 0), HorizontalAlignment = HorizontalAlignment.Center,
                Fill = tasks.Count == 0 ? null : selected ? new SolidColorBrush(Microsoft.UI.Colors.White) : Palette.Accent,
            });
            var chip = new ToggleButton { IsChecked = selected, Width = 52, Height = 64, Padding = new Thickness(0, 4, 0, 4), Content = panel };
            ToolTipService.SetToolTip(chip, L.DayHeader(day) + (tasks.Count > 0 ? $" · {tasks.Count}" : ""));
            chip.Click += (_, _) => FilterDay(selected ? null : day);
            WeekStrip.Children.Add(chip);
        }
    }

    private void FilterDay(DateOnly? day)
    {
        Vm.DayFilter = day;
        Vm.Refresh();
        UpdateChrome();
    }

    private async void Nav_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer is not NavigationViewItem { Tag: string tag }) return;
        if (tag == "sync") await _app.SyncNowAsync();
        else if (tag == "newproject") await NewProjectAsync();
    }

    private void Search_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
        if (string.IsNullOrWhiteSpace(sender.Text)) { Nav.SelectedItem = TodayItem; return; }
        _suppressSelection = true;
        Nav.SelectedItem = null;
        _suppressSelection = false;
        ShowSettings(false);
        Show(new ViewSpec(ViewKind.Search, Query: sender.Text));
    }

    private void Search_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) => TaskList.Focus(FocusState.Keyboard);

    // ---- list interaction -----------------------------------------------------------------

    private void TaskList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TaskList.SelectedItem is TaskRow row) OpenDetail(row.Id);
        else if (TaskList.SelectedItem is HeaderRow) TaskList.SelectedItem = null;
    }

    public void OpenTask(long id)
    {
        if (Settings.Visibility == Visibility.Visible) Nav.SelectedItem = TodayItem;
        OpenDetail(id);
    }

    private void OpenDetail(long id)
    {
        DetailColumn.Width = new GridLength(ActualWidth > 1100 ? 420 : 360);
        Detail.Show(id);
    }

    private void CloseDetail()
    {
        Detail.Flush();
        DetailColumn.Width = new GridLength(0);
        TaskList.SelectedItem = null;
    }

    private void ToggleDone(TaskRow row)
    {
        var before = row.Task;
        _app.Repo.SetDone(before.Id, !before.Done);
        if (!before.Done)
        {
            ShowUndo(L.F(before.IsRepeating ? "task_done_repeat" : "task_done", before.Title), () => _app.Repo.Update(before));
            ElementSoundPlayer.Play(ElementSoundKind.Invoke);
        }
    }

    private void Check_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is TaskRow row) ToggleDone(row);
    }

    /// <summary>Row the shared context menu was opened for.</summary>
    private TaskRow? RowOf(object sender) => _menuRow;

    private MenuFlyout? _rowMenu;
    private MenuFlyoutItem? _rowFavoriteItem;

    private static MenuFlyoutItem MenuItem(string text, string glyph, RoutedEventHandler click)
    {
        var item = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
        item.Click += click;
        return item;
    }

    /// <summary>One menu shared by all task rows (a menu per row made long lists slow).</summary>
    private MenuFlyout RowMenu()
    {
        if (_rowMenu is not null) return _rowMenu;
        _rowFavoriteItem = MenuItem(L.S("favorite"), "", Ctx_Favorite);
        _rowMenu = new MenuFlyout();
        _rowMenu.Items.Add(MenuItem(L.S("action_done"), "", Ctx_Done));
        _rowMenu.Items.Add(MenuItem(L.S("tab_today"), "", Ctx_Today));
        _rowMenu.Items.Add(MenuItem(L.S("tomorrow"), "", Ctx_Tomorrow));
        _rowMenu.Items.Add(_rowFavoriteItem);
        _rowMenu.Items.Add(new MenuFlyoutSeparator());
        _rowMenu.Items.Add(MenuItem(L.S("delete"), "", Ctx_Delete));
        return _rowMenu;
    }

    /// <summary>Finds the element of type <typeparamref name="T"/> that contains <paramref name="source"/>.</summary>
    private static T? Ancestor<T>(object? source, DependencyObject stop) where T : DependencyObject
    {
        var node = source as DependencyObject;
        while (node is not null && node != stop)
        {
            if (node is T match) return match;
            node = VisualTreeHelper.GetParent(node);
        }
        return null;
    }

    /// <summary>Right click, press and hold, Shift+F10 or the menu key on a task row.</summary>
    private void TaskList_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        var container = Ancestor<ListViewItem>(args.OriginalSource, TaskList);
        if (container is null || TaskList.ItemFromContainer(container) is not TaskRow row) return;
        args.Handled = true;
        _menuRow = row;
        var menu = RowMenu();
        _rowFavoriteItem!.Icon = new FontIcon { Glyph = row.Task.IsFavorite ? "" : "" };
        if (args.TryGetPosition(container, out var point)) menu.ShowAt(container, new FlyoutShowOptions { Position = point });
        else menu.ShowAt(container);
    }

    // ---- project context menu (navigation pane) --------------------------------------------

    private void Nav_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        var item = Ancestor<NavigationViewItem>(args.OriginalSource, Nav);
        if (item?.Tag is not string tag || !tag.StartsWith("p:") || !long.TryParse(tag[2..], out var id) || id <= 0) return;
        if (_app.Repo.GetProject(id) is not { } project) return;
        args.Handled = true;

        var menu = new MenuFlyout();
        menu.Items.Add(MenuItem(L.S("win_open"), "", (_, _) => Nav.SelectedItem = item));
        menu.Items.Add(MenuItem(L.S(project.IsFavorite ? "project_favorite_remove" : "project_favorite_add"), project.IsFavorite ? "" : "",
            (_, _) => _ = UpdateProjectAsync(project, null, b => b["is_favorite"] = !project.IsFavorite)));
        menu.Items.Add(MenuItem(L.S("project_edit"), "", (_, _) => _ = EditProjectAsync(project)));
        menu.Items.Add(MenuItem(L.S("project_archive"), "", (_, _) => _ = UpdateProjectAsync(project, L.S("project_archived"), b => b["is_archived"] = true)));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(MenuItem(L.S("delete"), "", (_, _) => _ = DeleteProjectAsync(project)));
        if (args.TryGetPosition(item, out var point)) menu.ShowAt(item, new FlyoutShowOptions { Position = point });
        else menu.ShowAt(item);
    }

    private async Task UpdateProjectAsync(Project project, string? doneMessage, Action<System.Text.Json.Nodes.JsonObject> change)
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
            if (doneMessage is not null) ShowUndo(doneMessage, null);
        }
        catch (Exception ex) { ShowUndo(AppServices.ErrorText(ex), null); }
    }

    private void RemoveProjectLocally(long id)
    {
        var shown = Vm.CurrentProject?.Id;
        var removed = _app.Repo.RemoveProject(id);
        if (shown is { } s && removed.Contains(s)) Nav.SelectedItem = TodayItem;
    }

    private async Task EditProjectAsync(Project project)
    {
        var title = new TextBox { Header = L.S("title"), Text = project.Title };
        var colors = new GridView { SelectionMode = ListViewSelectionMode.Single, Header = L.S("color") };
        foreach (var hex in Palette.Swatches)
        {
            var swatch = new GridViewItem { Tag = hex, Content = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Palette.Brush(hex) } };
            colors.Items.Add(swatch);
            if (string.Equals(hex.TrimStart('#'), project.HexColor.TrimStart('#'), StringComparison.OrdinalIgnoreCase)) colors.SelectedItem = swatch;
        }
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(title);
        panel.Children.Add(colors);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = L.S("project_edit"),
            Content = panel,
            PrimaryButtonText = L.S("save"),
            CloseButtonText = L.S("cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(title.Text)) return;
        var hexColor = ((colors.SelectedItem as GridViewItem)?.Tag as string ?? project.HexColor).TrimStart('#');
        await UpdateProjectAsync(project, L.S("project_saved"), b =>
        {
            b["title"] = title.Text.Trim();
            b["hex_color"] = hexColor;
        });
    }

    private async Task DeleteProjectAsync(Project project)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = L.S("project_delete_title"),
            Content = L.F("project_delete_text", project.Title),
            PrimaryButtonText = L.S("delete"),
            CloseButtonText = L.S("cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        if (_app.Client() is not { } api) return;
        try
        {
            await api.DeleteProjectAsync(project.Id);
            RemoveProjectLocally(project.Id);
            ShowUndo(L.S("project_deleted"), null);
        }
        catch (Exception ex) { ShowUndo(AppServices.ErrorText(ex), null); }
    }

    private void Ctx_Done(object sender, RoutedEventArgs e) { if (RowOf(sender) is { } r) ToggleDone(r); }

    private void Reschedule(TaskRow row, DateOnly day)
    {
        var before = row.Task;
        _app.Repo.Reschedule(before.Id, day);
        ShowUndo(L.S("task_rescheduled"), () => _app.Repo.Update(before));
    }

    private void Ctx_Today(object sender, RoutedEventArgs e) { if (RowOf(sender) is { } r) Reschedule(r, DateOnly.FromDateTime(DateTime.Now)); }
    private void Ctx_Tomorrow(object sender, RoutedEventArgs e) { if (RowOf(sender) is { } r) Reschedule(r, DateOnly.FromDateTime(DateTime.Now).AddDays(1)); }
    private void Ctx_Favorite(object sender, RoutedEventArgs e) { if (RowOf(sender) is { } r) _app.Repo.ToggleFavorite(r.Id); }

    private void Ctx_Delete(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is not { } r) return;
        var before = r.Task;
        _app.Repo.Delete(before.Id);
        if (Detail.TaskId == before.Id) CloseDetail();
        ShowUndo(L.S("task_deleted"), () => _app.Repo.Restore(before));
    }

    private void TaskList_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (TaskList.SelectedItem is not TaskRow row) return;
        if (e.Key == VirtualKey.Space) { ToggleDone(row); e.Handled = true; }
        else if (e.Key == VirtualKey.Delete)
        {
            var before = row.Task;
            _app.Repo.Delete(before.Id);
            CloseDetail();
            ShowUndo(L.S("task_deleted"), () => _app.Repo.Restore(before));
            e.Handled = true;
        }
    }

    private void ShowUndo(string message, Action? undo)
    {
        _undo = undo;
        UndoBar.Severity = InfoBarSeverity.Informational;
        UndoBar.Message = message;
        UndoBar.ActionButton.Visibility = undo is null ? Visibility.Collapsed : Visibility.Visible;
        UndoBar.IsOpen = true;
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(5);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => { if (UndoBar.Message == message) UndoBar.IsOpen = false; };
        timer.Start();
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        _undo?.Invoke();
        _undo = null;
        UndoBar.IsOpen = false;
    }

    // ---- toolbar --------------------------------------------------------------------------

    private void MoveOverdue_Click(object sender, RoutedEventArgs e)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        foreach (var t in TaskFilters.Overdue(_app.Repo.Tasks())) _app.Repo.Reschedule(t.Id, today);
    }

    private void Sort_Click(object sender, RoutedEventArgs e)
    {
        Vm.Sort = ((sender as FrameworkElement)?.Tag as string) switch { "priority" => ListSort.Priority, "title" => ListSort.Title, _ => ListSort.Due };
        Vm.Refresh();
    }

    private async void ShowDone_Click(object sender, RoutedEventArgs e)
    {
        Vm.ShowDone = ShowDoneToggle.IsChecked == true;
        Vm.Refresh();
        if (Vm.ShowDone) await Vm.LoadRemoteAsync();
        UpdateChrome();
    }

    private async Task NewProjectAsync()
    {
        var title = new TextBox { Header = L.S("title") };
        var parent = new ComboBox { Header = L.S("no_parent_project"), HorizontalAlignment = HorizontalAlignment.Stretch };
        parent.Items.Add(new ComboBoxItem { Content = L.S("no_parent_project"), Tag = 0L });
        foreach (var p in _app.Repo.Projects().Where(p => p.Id > 0)) parent.Items.Add(new ComboBoxItem { Content = p.Title, Tag = p.Id });
        parent.SelectedIndex = 0;
        var colors = new GridView { SelectionMode = ListViewSelectionMode.Single };
        foreach (var hex in Palette.Swatches)
            colors.Items.Add(new GridViewItem { Tag = hex, Content = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Palette.Brush(hex) } });
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(title);
        panel.Children.Add(parent);
        panel.Children.Add(colors);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = L.S("new_project"),
            Content = panel,
            PrimaryButtonText = L.S("create"),
            CloseButtonText = L.S("cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(title.Text)) return;
        if (_app.Client() is not { } api) return;
        try
        {
            var created = await api.CreateProjectAsync(new ProjectCreate
            {
                Title = title.Text.Trim(),
                HexColor = (colors.SelectedItem as GridViewItem)?.Tag as string ?? "",
                ParentProjectId = (long)((ComboBoxItem)parent.SelectedItem).Tag,
            });
            var views = await api.ProjectViewsAsync(created.Id);
            created.Views = views;
            _app.Repo.AddProject(Mapping.ToProject(created));
            RebuildNav();
            if (FindNav(Nav.MenuItems, "p:" + created.Id) is { } item) Nav.SelectedItem = item;
        }
        catch (Exception ex) { ShowUndo(AppServices.ErrorText(ex), null); }
    }
}
