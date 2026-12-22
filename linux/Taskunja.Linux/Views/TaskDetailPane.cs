using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Taskunja.App.Controls;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;
using Taskunja.Core;
using Taskunja.Core.Api;
using Taskunja.Core.Logic;

namespace Taskunja.App.Views;

/// <summary>Editable task details. Edits are kept in a draft and saved after a short pause.</summary>
public sealed class TaskDetailPane : UserControl
{
    private static readonly (long Seconds, int Mode, string Key)[] RepeatOptions =
    [
        (0, 0, "repeat_none"), (86_400, 0, "repeat_daily"), (7 * 86_400, 0, "repeat_weekly"),
        (14 * 86_400, 0, "repeat_biweekly"), (0, 1, "repeat_monthly"), (365 * 86_400, 0, "repeat_yearly"), (-1, 0, ""),
    ];

    /// <summary>Date and time inputs that belong together.</summary>
    private sealed class DateInput
    {
        public readonly CalendarDatePicker Date = new() { HorizontalAlignment = HorizontalAlignment.Stretch, SelectedDateFormat = CalendarDatePickerFormat.Short, PlaceholderText = "", FirstDayOfWeek = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek };
        public readonly TimePicker Time = new() { HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 0, ClockIdentifier = CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('H') ? "24HourClock" : "12HourClock" };
        public readonly Control View;

        public DateInput(string name, Button? button)
        {
            AutomationProperties.SetName(Date, name);
            AutomationProperties.SetName(Time, name);
            var row = Ui.Columns("*,Auto", 6, Date);
            if (button is not null) row.Children.Add(button.At(1));
            View = Ui.Col(6, row, Time);
        }

        public void Set(DateTimeOffset? value)
        {
            Date.SelectedDate = value?.LocalDateTime.Date;
            Time.SelectedTime = value?.LocalDateTime.TimeOfDay;
        }

        public DateTimeOffset? Get(int defaultHour) => Date.SelectedDate is { } d
            ? new DateTimeOffset(DateTime.SpecifyKind(d.Date, DateTimeKind.Local).Add(Time.SelectedTime ?? TimeSpan.FromHours(defaultHour)))
            : null;
    }

    private readonly AppServices _app = AppServices.Instance;
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private readonly ScrollViewer _scroller;
    private readonly TextBlock _identifier = Ui.Text("", "caption"), _progressText = Ui.Text("", "muted"), _footer = Ui.Wrapped("", "caption");
    private readonly TextBlock _attachmentsHeader = Ui.Text("", "strong"), _commentsHeader = Ui.Text("", "strong");
    private readonly Button _favorite, _done;
    private readonly ComboBox _project = new() { HorizontalAlignment = HorizontalAlignment.Stretch }, _repeat = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly DateInput _due, _start, _end, _reminder;
    private readonly Expander _moreDates;
    private readonly StackPanel _reminders = new(), _attachments = new(), _comments = new() { Spacing = 8 };
    private readonly List<MenuItem> _relativeReminders = [];
    private readonly NumericUpDown _repeatDays = new() { Minimum = 1, Maximum = 3650, Increment = 1, FormatString = "0", Width = 130 };
    private readonly StackPanel _customRepeat;
    private readonly CheckBox _fromDone;
    private readonly RadioButton[] _priorities;
    private readonly WrapPanel _labels = new() { ItemSpacing = 6, LineSpacing = 6 }, _labelMatches = new() { ItemSpacing = 6, LineSpacing = 6 };
    private readonly Slider _progress = new() { Minimum = 0, Maximum = 100, TickFrequency = 10, IsSnapToTickEnabled = true };
    private readonly ContentControl _color = new();
    private readonly ProgressBar _online = new ProgressBar { IsIndeterminate = true, IsVisible = false }.Cls("thin");

    private TaskItem? _draft;
    private List<Project> _projects = [];
    /// <summary>Description text as last seen, to recognise Enter for the bullet list.</summary>
    private string _descriptionText = "";
    private bool _dirty, _loading;
    private CancellationTokenSource? _onlineCts;

    internal readonly TextBox TitleBox = new() { FontSize = 19, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
    internal readonly TextBox Description = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 110, MaxHeight = 400, PlaceholderText = L.S("description_hint") };
    internal readonly TextBox LabelSearch = new() { PlaceholderText = L.S("label_search_or_create") };
    internal readonly TextBox CommentBox = new() { PlaceholderText = L.S("comment_hint"), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 160 };

    public long TaskId => _draft?.Id ?? 0;
    public event Action? CloseRequested;
    public event Action<TaskItem>? Deleted;

    public TaskDetailPane()
    {
        _saveTimer.Tick += (_, _) => Flush();

        // Header
        _favorite = Ui.IconButton("star", L.S("favorite"), () => Edit(t => t with { IsFavorite = !t.IsFavorite }), 18);
        var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        menu.Items.Add(Ui.Item(L.S("open_in_browser"), "globe", OpenInBrowser));
        menu.Items.Add(Ui.Item(L.S("win_copy"), "copy", () => CopyAsync().Fire()));
        menu.Items.Add(new Separator());
        menu.Items.Add(Ui.Item(L.S("delete"), "delete", Delete));
        var more = new Button { Content = new Icon("more_horizontal", 18), Flyout = menu }.Cls("flat");
        var header = Ui.Columns("*,Auto,Auto,Auto", 2, _identifier, _favorite, more, Ui.IconButton("dismiss", L.S("win_close"), () => CloseRequested?.Invoke(), 18));

        _done = new Button { Width = 34, Height = 34, Padding = new Thickness(0), CornerRadius = new CornerRadius(17), VerticalAlignment = VerticalAlignment.Top, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center }.Cls("flat").Tip(L.S("action_done"));
        _done.Click += (_, _) =>
        {
            if (_draft is { Done: false }) _app.Sounds.TaskDone();
            Edit(t => t with { Done = !t.Done, DoneAt = t.Done ? null : DateTimeOffset.Now });
        };
        AutomationProperties.SetName(TitleBox, L.S("title"));
        TitleBox.TextChanged += (_, _) => { if (!string.IsNullOrWhiteSpace(TitleBox.Text)) Edit(t => t with { Title = TitleBox.Text.Trim() }); };
        _project.SelectionChanged += (_, _) =>
        {
            if (_project.SelectedIndex >= 0 && _project.SelectedIndex < _projects.Count && _projects[_project.SelectedIndex].Id is var id)
                Edit(t => t.ProjectId == id ? t : t with { ProjectId = id, BucketId = 0 });
        };

        // Dates
        _due = Dates("due_date");
        _start = Dates("start_date");
        _end = Dates("end_date");
        _moreDates = new Expander
        {
            Header = L.S("win_more_dates"), HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = Ui.Col(8, Ui.Text(L.S("start_date")), _start.View, Ui.Text(L.S("end_date")), _end.View),
        };

        // Reminders
        var reminderMenu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        foreach (var (key, seconds) in new[] { ("reminder_at_due", 0L), ("reminder_15_min", -900L), ("reminder_1_hour", -3600L), ("reminder_1_day", -86_400L) })
        {
            var item = Ui.Item(L.S(key), "alert", () => AddReminder(new Reminder(RelativePeriod: seconds, RelativeTo: "due_date")));
            _relativeReminders.Add(item);
            reminderMenu.Items.Add(item);
        }
        var confirm = new Button { Content = new Icon("checkmark") }.Cls("accent").Tip(L.S("add_reminder"));
        _reminder = new DateInput(L.S("reminder_custom"), confirm);
        _reminder.View.IsVisible = false;
        confirm.Click += (_, _) =>
        {
            if (_reminder.Get(_app.Settings.Current.DefaultHour) is { } at) AddReminder(new Reminder(Absolute: at));
            _reminder.View.IsVisible = false;
        };
        reminderMenu.Items.Add(new Separator());
        reminderMenu.Items.Add(Ui.Item(L.S("reminder_custom"), "calendar_clock", () =>
        {
            _reminder.Set(_draft?.DueDate ?? DateTimeOffset.Now.AddHours(1));
            _reminder.View.IsVisible = true;
        }));
        var addReminder = new Button { Content = Ui.Row(6, new Icon("add", 13), Ui.Text(L.S("add_reminder"))), FontSize = 12, Padding = new Thickness(8, 4), Flyout = reminderMenu };

        // Repeat
        _repeat.ItemsSource = RepeatOptions.Select(o => o.Key.Length == 0 ? L.S("repeat_custom_prefix") + " …" : L.S(o.Key)).ToList();
        _repeat.SelectionChanged += (_, _) => RepeatChanged();
        _repeatDays.ValueChanged += (_, _) => { if (_repeat.SelectedIndex == RepeatOptions.Length - 1) RepeatChanged(); };
        _customRepeat = Ui.Row(8, Ui.Text(L.S("repeat_custom_prefix")), _repeatDays, Ui.Text(L.S("days")));
        _fromDone = new CheckBox { Content = Ui.Wrapped(L.S("repeat_from_done")) };
        _fromDone.IsCheckedChanged += (_, _) => RepeatChanged();

        // Priority
        var priorities = new UniformGrid { Columns = 3 };
        _priorities = Enumerable.Range(0, 6).Select(p =>
        {
            var button = new RadioButton { Content = L.S("priority_" + p), GroupName = "priority" };
            button.IsCheckedChanged += (_, _) => { if (button.IsChecked == true) Edit(t => t with { Priority = p }); };
            priorities.Children.Add(button);
            return button;
        }).ToArray();

        // Labels
        LabelSearch.TextChanged += (_, _) => ShowLabelMatches();
        LabelSearch.GotFocus += (_, _) => ShowLabelMatches();
        LabelSearch.KeyDown += (_, e) =>
        {
            if (e.Key != Avalonia.Input.Key.Enter) return;
            e.Handled = true;
            AddLabel(LabelSearch.Text ?? "");
        };

        _progress.ValueChanged += (_, e) => Edit(t => t with { PercentDone = Math.Round(e.NewValue) / 100.0 });
        Description.TextChanged += (_, _) => DescriptionChanged();

        var send = new Button { Content = new Icon("send"), VerticalAlignment = VerticalAlignment.Bottom }.Cls("accent").Tip(L.S("send"));
        send.Click += (_, _) => SendCommentAsync().Fire();
        var progressHeader = Ui.Columns("*,Auto", 0, Ui.Text(L.S("progress")), _progressText);
        AutomationProperties.SetName(_progress, L.S("progress"));

        var panel = Ui.Col(14, header, Ui.Columns("Auto,*", 8, _done, TitleBox), Ui.Field(L.S("project"), _project),
            Ui.Col(4, Ui.Text(L.S("due_date")), _due.View), _moreDates,
            Ui.Col(6, Ui.Columns("*,Auto", 0, Ui.Text(L.S("reminders")), addReminder), _reminders, _reminder.View),
            Ui.Col(6, Ui.Field(L.S("repeat"), _repeat), _customRepeat, _fromDone),
            Ui.Col(2, Ui.Text(L.S("priority")), priorities),
            Ui.Col(6, Ui.Text(L.S("labels")), _labels, LabelSearch, _labelMatches),
            Ui.Col(0, progressHeader, _progress),
            Ui.Col(6, Ui.Text(L.S("color")), _color),
            Ui.Field(L.S("description"), Description),
            Ui.Col(4, Ui.Columns("*,Auto", 0, _attachmentsHeader, Ui.IconButton("attach", L.S("add_attachment"), () => AddAttachmentAsync().Fire())), _attachments),
            Ui.Col(6, _commentsHeader, _comments, Ui.Columns("*,Auto", 6, CommentBox, send)), _online, _footer);
        panel.Margin = new Thickness(20, 12, 20, 32);
        _scroller = new ScrollViewer { Content = panel };
        Content = _scroller;
    }

    private DateInput Dates(string key)
    {
        DateInput? input = null;
        input = new DateInput(L.S(key), Ui.IconButton("dismiss", L.S("remove"), () => { input!.Set(null); DatesChanged(); }));
        input.Date.SelectedDateChanged += (_, _) => DatesChanged();
        input.Time.SelectedTimeChanged += (_, _) => DatesChanged();
        return input;
    }

    // ---- load / save ----------------------------------------------------------------------

    public void Show(long id)
    {
        Flush();
        var task = _app.Repo.Get(_app.Repo.Resolve(id));
        if (task is null) return;
        _draft = task;
        _dirty = false;
        _scroller.Offset = default;
        _reminder.View.IsVisible = false;
        LabelSearch.Text = CommentBox.Text = "";
        _labelMatches.Children.Clear();
        Populate(task);
        LoadOnlineAsync(task.Id).Fire();
    }

    /// <summary>Picks up server changes for the open task unless the user is editing it.</summary>
    public void RefreshFromRepo()
    {
        if (_draft is null || _dirty) return;
        var fresh = _app.Repo.Get(_app.Repo.Resolve(_draft.Id));
        if (fresh is null || fresh.Equals(_draft)) return;
        var sync = fresh with { Dirty = _draft.Dirty, LabelsDirty = _draft.LabelsDirty };
        _draft = fresh;
        // After a sync usually only the "not synced" flag differs: leave the inputs (and the cursor) alone.
        if (sync.Equals(_draft with { Dirty = sync.Dirty, LabelsDirty = sync.LabelsDirty }) && SameInputs(fresh)) UpdateStatic(fresh);
        else Populate(fresh);
    }

    private bool SameInputs(TaskItem t) =>
        (TitleBox.Text ?? "").Trim() == t.Title && _descriptionText == HtmlText.ToPlain(t.Description)
        && _project.SelectedIndex >= 0 && _project.SelectedIndex < _projects.Count && _projects[_project.SelectedIndex].Id == t.ProjectId
        && _due.Get(0) == t.DueDate && _start.Get(0) == t.StartDate && _end.Get(0) == t.EndDate
        && _priorities[Math.Clamp(t.Priority, 0, 5)].IsChecked == true && Math.Round(_progress.Value) == Math.Round(t.PercentDone * 100)
        && _repeat.SelectedIndex == RepeatIndex(t);

    public void Flush()
    {
        _saveTimer.Stop();
        if (_draft is null || !_dirty) return;
        _dirty = false;
        // The task may have received its server id or new sync data since the draft was loaded.
        var id = _app.Repo.Resolve(_draft.Id);
        if (_app.Repo.Get(id) is not { } current) return;
        _draft = _draft with { Id = id, Raw = current.Raw, Identifier = current.Identifier, Index = current.Index, LabelsDirty = current.LabelsDirty };
        _app.Repo.Update(_draft);
    }

    private void Edit(Func<TaskItem, TaskItem> change)
    {
        if (_loading || _draft is null) return;
        var next = change(_draft);
        // Inputs raise change events after being filled: ignore edits that change nothing.
        if (next.Equals(_draft)) return;
        _draft = next;
        _dirty = true;
        _saveTimer.Stop();
        _saveTimer.Start();
        UpdateStatic(_draft);
    }

    private static int RepeatIndex(TaskItem t)
    {
        var i = t.RepeatMode == 1 ? 4 : Array.FindIndex(RepeatOptions, o => o.Mode == 0 && o.Seconds == t.RepeatAfter);
        return i < 0 ? RepeatOptions.Length - 1 : i;
    }

    private void Populate(TaskItem t)
    {
        _loading = true;
        try
        {
            TitleBox.Text = t.Title;
            _descriptionText = HtmlText.ToPlain(t.Description);
            Description.Text = _descriptionText;
            _projects = _app.Repo.Projects().Where(p => p.Id > 0).OrderBy(p => p.Position).ToList();
            _project.ItemsSource = _projects.Select(p => p.Title).ToList();
            _project.SelectedIndex = _projects.FindIndex(p => p.Id == t.ProjectId);
            _due.Set(t.DueDate);
            _start.Set(t.StartDate);
            _end.Set(t.EndDate);
            _moreDates.IsExpanded = t.StartDate is not null || t.EndDate is not null;

            _repeatDays.Value = Math.Max(1, t.RepeatAfter / 86_400);
            _fromDone.IsChecked = t.RepeatMode == 2;
            _repeat.SelectedIndex = RepeatIndex(t);
            _customRepeat.IsVisible = _repeat.SelectedIndex == RepeatOptions.Length - 1;
            _fromDone.IsVisible = t.RepeatAfter > 0;

            _priorities[Math.Clamp(t.Priority, 0, 5)].IsChecked = true;
            _progress.Value = Math.Round(t.PercentDone * 100);
            _color.Content = Ui.Swatches(t.HexColor, allowNone: true, hex => Edit(x => x with { HexColor = hex }));
            UpdateStatic(t);
        }
        finally { _loading = false; }
    }

    /// <summary>Parts that are re-rendered after every edit (cheap).</summary>
    private void UpdateStatic(TaskItem t)
    {
        _identifier.Text = t.Identifier;
        _favorite.Content = new Icon(t.IsFavorite ? "star_filled" : "star", 18) { Foreground = t.IsFavorite ? Palette.Brush(Ui.StarColor) : Palette.Secondary };
        _done.Content = TaskRowView.CheckRing(t, 24);
        _progressText.Text = $"{Math.Round(t.PercentDone * 100)} %";
        foreach (var item in _relativeReminders) item.IsEnabled = t.DueDate is not null;

        _reminders.Children.Clear();
        for (var i = 0; i < t.Reminders.Count; i++)
        {
            var index = i;
            _reminders.Children.Add(Ui.Columns("*,Auto", 6, Ui.Wrapped(ReminderText(t.Reminders[i], t)),
                Ui.IconButton("dismiss", L.S("remove"), () => Edit(x => x with { Reminders = x.Reminders.Where((_, j) => j != index).ToList() }), 13)));
        }

        _labels.Children.Clear();
        foreach (var l in t.Labels)
        {
            var c = Palette.Parse(l.HexColor) ?? Palette.NeutralLabel;
            var chip = new Button
            {
                Padding = new Thickness(9, 3), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(0),
                Background = Palette.Brush(Color.FromArgb(45, c.R, c.G, c.B)),
                Content = Ui.Row(5, new TextBlock { Text = l.Title, FontSize = 12 }, new Icon("dismiss", 11)),
            }.Tip($"{L.S("remove")}: {l.Title}");
            chip.Click += (_, _) => Edit(x => x with { Labels = x.Labels.Where(y => y != l).ToList() });
            _labels.Children.Add(chip);
        }
        _labels.IsVisible = t.Labels.Count > 0;

        var footer = new List<string>();
        if (t.Created is { } created) footer.Add(L.F("created_at", L.Friendly(created)));
        if (t.Updated is { } updated) footer.Add(L.F("updated_at", L.Friendly(updated)));
        if (t.HasPendingChanges) footer.Add(L.S("not_synced_yet"));
        _footer.Text = string.Join("\n", footer);
    }

    private static string ReminderText(Reminder r, TaskItem t)
    {
        if (string.IsNullOrEmpty(r.RelativeTo)) return r.Absolute is { } a ? L.Friendly(a) : "–";
        var minutes = r.RelativePeriod / 60;
        var baseName = r.RelativeTo switch { "start_date" => L.S("start_date"), "end_date" => L.S("end_date"), _ => L.S("due_date") };
        static string Dur(long m) => m % 1440 == 0 ? $"{m / 1440} d" : m % 60 == 0 ? $"{m / 60} h" : $"{m} min";
        var text = minutes == 0 ? L.F("reminder_at", baseName) : minutes < 0 ? L.F("reminder_before", Dur(-minutes), baseName) : L.F("reminder_after", Dur(minutes), baseName);
        return r.Resolve(t) is { } at ? $"{text} ({L.Friendly(at)})" : text;
    }

    // ---- edits ----------------------------------------------------------------------------

    private void DescriptionChanged()
    {
        // "- " at the start of a line becomes a bullet, Enter continues the list.
        var typed = HtmlText.Normalize(Description.Text ?? "");
        var (text, cursor) = HtmlText.FormatInput(_descriptionText, typed, Description.CaretIndex);
        _descriptionText = text; // set first: changing the text below raises this event again
        if (text != typed)
        {
            Description.Text = text;
            Description.CaretIndex = Math.Min(cursor, text.Length);
        }
        // Only rewrite the (HTML) description when the visible text really changed.
        if (_draft is null || text == HtmlText.ToPlain(_draft.Description)) return;
        Edit(t => t with { Description = HtmlText.FromPlain(text) });
    }

    private void DatesChanged()
    {
        if (_loading) return;
        var h = _app.Settings.Current.DefaultHour;
        // Picking a day without a time uses the default time – show it.
        _loading = true;
        try
        {
            foreach (var input in new[] { _due, _start, _end })
                if (input.Date.SelectedDate is not null && input.Time.SelectedTime is null) input.Time.SelectedTime = TimeSpan.FromHours(h);
        }
        finally { _loading = false; }
        Edit(t => t with { DueDate = _due.Get(h), StartDate = _start.Get(h), EndDate = _end.Get(h) });
    }

    private void AddReminder(Reminder r) => Edit(t => t.Reminders.Contains(r) ? t : t with { Reminders = [.. t.Reminders, r] });

    private void RepeatChanged()
    {
        var i = _repeat.SelectedIndex;
        if (_loading || i < 0) return;
        var custom = i == RepeatOptions.Length - 1;
        var (seconds, mode, _) = RepeatOptions[i];
        if (custom) seconds = (long)(_repeatDays.Value ?? 1) * 86_400;
        _customRepeat.IsVisible = custom;
        _fromDone.IsVisible = seconds > 0;
        var addsDue = _draft?.DueDate is null && (seconds > 0 || mode == 1);
        Edit(t => t with
        {
            RepeatAfter = seconds,
            RepeatMode = mode == 1 ? 1 : _fromDone.IsChecked == true && seconds > 0 ? 2 : 0,
            DueDate = t.DueDate ?? (addsDue ? TaskFilters.StartOfDay().AddHours(_app.Settings.Current.DefaultHour) : null),
        });
        if (!addsDue || _draft is null) return;
        _loading = true;
        try { _due.Set(_draft.DueDate); }
        finally { _loading = false; }
    }

    private void ShowLabelMatches()
    {
        _labelMatches.Children.Clear();
        var q = (LabelSearch.Text ?? "").Trim();
        if (_draft is null || (q.Length == 0 && !LabelSearch.IsFocused)) return;
        var used = _draft.Labels.Select(l => l.Title).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var all = _app.Repo.Labels();
        void Match(string text, string title)
        {
            var b = Ui.Button(text, () => AddLabel(title));
            b.FontSize = 12;
            b.Padding = new Thickness(8, 3);
            _labelMatches.Children.Add(b);
        }
        foreach (var l in all.Where(l => !used.Contains(l.Title) && l.Title.Contains(q, StringComparison.CurrentCultureIgnoreCase)).Take(8)) Match(l.Title, l.Title);
        if (q.Length > 0 && !all.Any(l => l.Title.Equals(q, StringComparison.CurrentCultureIgnoreCase))) Match(L.F("create_label", q), q);
    }

    internal void AddLabel(string title)
    {
        title = title.Trim();
        if (title.Length == 0) return;
        var existing = _app.Repo.Labels().FirstOrDefault(l => l.Title.Equals(title, StringComparison.CurrentCultureIgnoreCase));
        // Unknown labels get id 0 and are created on the server during the next sync.
        var label = existing is not null ? new LabelRef(existing.Id, existing.Title, existing.HexColor) : new LabelRef(0, title);
        Edit(t => t.Labels.Any(l => l.Title.Equals(label.Title, StringComparison.CurrentCultureIgnoreCase)) ? t : t with { Labels = [.. t.Labels, label] });
        LabelSearch.Text = "";
        ShowLabelMatches();
    }

    private void Delete()
    {
        if (_draft is not { } t) return;
        _saveTimer.Stop();
        _dirty = false;
        _draft = null;
        _app.Repo.Delete(t.Id);
        CloseRequested?.Invoke();
        Deleted?.Invoke(t);
    }

    private void OpenInBrowser()
    {
        if (_draft is { Id: > 0 } t && _app.Settings.Session is { } s) LinuxPaths.Open($"{VikunjaClient.FrontendUrl(s.ApiUrl)}/tasks/{t.Id}");
    }

    private async Task CopyAsync()
    {
        if (_draft is not { } t || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard) return;
        var description = HtmlText.ToPlain(t.Description);
        await clipboard.SetTextAsync(t.Title + (t.DueDate is { } d ? "\n" + L.Friendly(d) : "") + (description.Length > 0 ? "\n\n" + description : ""));
    }

    // ---- online data ----------------------------------------------------------------------

    private async Task LoadOnlineAsync(long id)
    {
        _onlineCts?.Cancel();
        _onlineCts = new CancellationTokenSource();
        var ct = _onlineCts.Token;
        RenderComments(id, []);
        RenderAttachments(id, []);
        _online.IsVisible = false;
        if (id <= 0 || _app.Client() is not { } api) return;
        _online.IsVisible = true;
        async Task Try<T>(Task<T> load, Action<T> show)
        {
            try
            {
                var result = await load;
                if (!ct.IsCancellationRequested) show(result);
            }
            catch (Exception) { /* offline: the local data stays */ }
        }
        await Task.WhenAll(
            Try(api.TaskAsync(id, ct), json => _app.Repo.ApplyServerTask(Mapping.ToTask(json))),
            Try(api.CommentsAsync(id, ct), list => RenderComments(id, list)),
            Try(api.AttachmentsAsync(id, ct), list => RenderAttachments(id, list)));
        if (!ct.IsCancellationRequested) _online.IsVisible = false;
    }

    /// <summary>Runs a server action; an error is shown below the comments.</summary>
    private async Task OnlineAsync(Func<VikunjaClient, Task> action)
    {
        if (_app.Client() is not { } api) return;
        _online.IsVisible = true;
        try { await action(api); }
        catch (Exception e) { _footer.Text = AppServices.ErrorText(e); }
        finally { _online.IsVisible = false; }
    }

    private void RenderComments(long taskId, List<CommentDto> comments)
    {
        if (_draft?.Id != taskId) return;
        _commentsHeader.Text = L.F("comments_count", comments.Count);
        _comments.Children.Clear();
        foreach (var c in comments.OrderBy(c => c.Created))
        {
            var text = new SelectableTextBlock { Text = HtmlText.ToPlain(c.Comment), TextWrapping = TextWrapping.Wrap };
            var card = Ui.Col(2, Ui.Columns("*,Auto", 8, Ui.Text(c.Author?.DisplayName ?? "", "strong"), Ui.Text(Core.Api.Dates.Parse(c.Created) is { } d ? L.Friendly(d) : "", "caption")), text);
            if (c.Author?.Username == _app.Settings.Session?.Username)
            {
                var delete = Ui.Button(L.S("delete"), () => OnlineAsync(async api =>
                {
                    await api.DeleteCommentAsync(taskId, c.Id);
                    RenderComments(taskId, comments.Where(x => x.Id != c.Id).ToList());
                }).Fire(), "link");
                delete.FontSize = 12;
                delete.Margin = new Thickness(-4, 0, 0, 0);
                card.Children.Add(delete);
            }
            _comments.Children.Add(new Border { Child = card, Padding = new Thickness(12, 8) }.Cls("card"));
        }
    }

    private void RenderAttachments(long taskId, List<AttachmentDto> attachments)
    {
        if (_draft?.Id != taskId) return;
        _attachmentsHeader.Text = L.F("attachments_count", attachments.Count);
        _attachments.Children.Clear();
        foreach (var a in attachments)
        {
            var open = new Button { Content = Ui.Wrapped($"{a.File.Name}  ({Size(a.File.Size)})") }.Cls("link");
            open.Click += (_, _) => OnlineAsync(api => OpenAttachmentAsync(api, a, taskId)).Fire();
            _attachments.Children.Add(Ui.Columns("Auto,*,Auto", 6, new Icon("attach").Cls("accent"), open, Ui.IconButton("delete", L.S("delete"), () => OnlineAsync(async api =>
            {
                await api.DeleteAttachmentAsync(taskId, a.Id);
                RenderAttachments(taskId, attachments.Where(x => x.Id != a.Id).ToList());
            }).Fire(), 14)));
        }
    }

    private static string Size(long bytes) => bytes switch
    {
        >= 1_048_576 => $"{bytes / 1_048_576.0:0.0} MB",
        >= 1024 => $"{bytes / 1024.0:0} KB",
        _ => $"{bytes} B",
    };

    private static async Task OpenAttachmentAsync(VikunjaClient api, AttachmentDto a, long taskId)
    {
        LinuxPaths.CreatePrivateDirectory(LinuxPaths.CacheDir);
        var safe = string.Concat(a.File.Name.Select(ch => ch is '/' or '\0' ? '_' : ch));
        var path = System.IO.Path.Combine(LinuxPaths.CacheDir, $"{a.Id}_{safe}");
        if (!File.Exists(path) || new FileInfo(path).Length != a.File.Size)
        {
            await using var fs = File.Create(path);
            await api.DownloadAttachmentAsync(taskId, a.Id, fs);
        }
        LinuxPaths.Open(path);
    }

    private async Task AddAttachmentAsync()
    {
        if (_draft is not { Id: > 0 } t || TopLevel.GetTopLevel(this) is not { } top) return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = L.S("add_attachment"), AllowMultiple = false });
        if (files.Count == 0) return;
        using var file = files[0];
        await OnlineAsync(async api =>
        {
            await using (var stream = await file.OpenReadAsync()) await api.UploadAttachmentAsync(t.Id, file.Name, stream, "");
            RenderAttachments(t.Id, await api.AttachmentsAsync(t.Id));
        });
    }

    internal async Task SendCommentAsync()
    {
        var text = (CommentBox.Text ?? "").Trim();
        if (text.Length == 0 || _draft is not { Id: > 0 } t) return;
        await OnlineAsync(async api =>
        {
            await api.AddCommentAsync(t.Id, HtmlText.FromPlain(text));
            CommentBox.Text = "";
            RenderComments(t.Id, await api.CommentsAsync(t.Id));
        });
    }
}
