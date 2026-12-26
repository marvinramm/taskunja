using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;
using Taskunja.Core;
using Taskunja.Core.Api;
using Taskunja.Core.Logic;
using Windows.ApplicationModel.DataTransfer;

namespace Taskunja.App.Views;

/// <summary>Editable task details. Edits are kept in a draft and saved after a short pause.</summary>
public sealed partial class TaskDetailPane : UserControl
{
    private readonly AppServices _app = AppServices.Instance;
    private readonly DispatcherQueueTimer _saveTimer;
    private TaskItem? _draft;
    /// <summary>The draft without the edits that are not saved yet.</summary>
    private TaskItem? _base;
    /// <summary>Description text as last seen (with "\n"), to recognise Enter for the bullet list.</summary>
    private string _descriptionText = "";
    private bool _dirty;
    private bool _loading;
    private CancellationTokenSource? _onlineCts;

    public long TaskId => _draft?.Id ?? 0;
    public event Action? CloseRequested;
    public event Action<TaskItem>? Deleted;

    private static readonly (long Seconds, int Mode, string Key)[] RepeatOptions =
    [
        (0, 0, "repeat_none"), (86_400, 0, "repeat_daily"), (7 * 86_400, 0, "repeat_weekly"),
        (14 * 86_400, 0, "repeat_biweekly"), (0, 1, "repeat_monthly"), (365 * 86_400, 0, "repeat_yearly"), (-1, 0, "win_custom"),
    ];

    public TaskDetailPane()
    {
        InitializeComponent();
        _saveTimer = DispatcherQueue.CreateTimer();
        _saveTimer.Interval = TimeSpan.FromMilliseconds(600);
        _saveTimer.IsRepeating = false;
        _saveTimer.Tick += (_, _) => Flush();

        foreach (var (_, _, key) in RepeatOptions) RepeatBox.Items.Add(key == "win_custom" ? L.S("repeat_custom_prefix") + " …" : L.S(key));
        for (var p = 0; p <= 5; p++) PriorityButtons.Items.Add(L.S("priority_" + p));
        ColorView.Items.Add(Swatch(""));
        foreach (var hex in Palette.Swatches) ColorView.Items.Add(Swatch(hex));
        // The time picker renders with the Windows regional format, so use its clock (12/24 h) as well.
        var clock = new Windows.Globalization.DateTimeFormatting.DateTimeFormatter("shorttime").Clock;
        foreach (var tp in new[] { DueTime, StartTime, EndTime, ReminderTime }) tp.ClockIdentifier = clock;
    }

    private static GridViewItem Swatch(string hex) => new()
    {
        Tag = hex,
        Content = new Border
        {
            Width = 22, Height = 22, CornerRadius = new CornerRadius(11),
            Background = Palette.Brush(hex) ?? new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderBrush = Palette.Outline, BorderThickness = new Thickness(hex.Length == 0 ? 1 : 0),
        },
    };

    // ---- load / save ----------------------------------------------------------------------

    public void Show(long id)
    {
        Flush();
        var task = _app.Repo.Get(_app.Repo.Resolve(id));
        if (task is null) return;
        _draft = _base = task;
        _dirty = false;
        Placeholder.Visibility = Visibility.Collapsed;
        Scroller.Visibility = Visibility.Visible;
        Scroller.ChangeView(null, 0, null, true);
        Populate(task);
        _ = LoadOnlineAsync(task.Id);
    }

    /// <summary>Picks up server changes for the open task unless the user is editing it.</summary>
    public void RefreshFromRepo()
    {
        if (_draft is null || _dirty) return;
        var id = _app.Repo.Resolve(_draft.Id);
        var fresh = _app.Repo.Get(id);
        if (fresh is null) return;
        if (!fresh.Equals(_draft) || fresh.Id != _draft.Id)
        {
            _draft = _base = fresh;
            Populate(fresh);
        }
    }

    public void Flush()
    {
        _saveTimer.Stop();
        if (_draft is null || !_dirty) return;
        _dirty = false;
        // The task may have received its server id or new sync data since the draft was loaded.
        var before = _base ?? _draft;
        _draft = _base = _draft with { Id = _app.Repo.Resolve(_draft.Id) };
        _app.Repo.Edit(before, _draft);
    }

    private void Edit(Func<TaskItem, TaskItem> change)
    {
        if (_loading || _draft is null) return;
        var next = change(_draft);
        // Controls raise change events asynchronously after being filled: ignore edits that change nothing.
        if (next.Equals(_draft)) return;
        _draft = next;
        _dirty = true;
        _saveTimer.Stop();
        _saveTimer.Start();
        UpdateStatic(_draft);
    }

    private static DateTimeOffset? Combine(CalendarDatePicker date, TimePicker time, int defaultHour)
    {
        if (date.Date is not { } d) return null;
        var t = time.SelectedTime ?? TimeSpan.FromHours(defaultHour);
        return new DateTimeOffset(new DateTime(d.Year, d.Month, d.Day, 0, 0, 0, DateTimeKind.Local).Add(t));
    }

    private static void SetPicker(CalendarDatePicker date, TimePicker time, DateTimeOffset? value)
    {
        date.Date = value is { } v ? new DateTimeOffset(v.LocalDateTime.Date) : null;
        time.SelectedTime = value?.LocalDateTime.TimeOfDay;
    }

    private void Populate(TaskItem t)
    {
        _loading = true;
        try
        {
            TitleBox.Text = t.Title;
            _descriptionText = HtmlText.ToPlain(t.Description);
            DescriptionBox.Text = _descriptionText;
            ProjectBox.Items.Clear();
            var projects = _app.Repo.Projects().Where(p => p.Id > 0).OrderBy(p => p.Position).ToList();
            foreach (var p in projects) ProjectBox.Items.Add(new ComboBoxItem { Content = p.Title, Tag = p.Id });
            ProjectBox.SelectedIndex = projects.FindIndex(p => p.Id == t.ProjectId);
            SetPicker(DueDate, DueTime, t.DueDate);
            SetPicker(StartDate, StartTime, t.StartDate);
            SetPicker(EndDate, EndTime, t.EndDate);
            DatesExpander.IsExpanded = t.StartDate is not null || t.EndDate is not null;

            var repeatIndex = t.RepeatMode == 1 ? 4 : Array.FindIndex(RepeatOptions, o => o.Mode == 0 && o.Seconds == t.RepeatAfter);
            if (repeatIndex < 0) repeatIndex = RepeatOptions.Length - 1;
            RepeatBox.SelectedIndex = repeatIndex;
            CustomRepeatRow.Visibility = repeatIndex == RepeatOptions.Length - 1 ? Visibility.Visible : Visibility.Collapsed;
            RepeatDays.Value = Math.Max(1, t.RepeatAfter / 86_400);
            FromDoneBox.IsChecked = t.RepeatMode == 2;
            FromDoneBox.Visibility = t.RepeatAfter > 0 ? Visibility.Visible : Visibility.Collapsed;

            PriorityButtons.SelectedIndex = Math.Clamp(t.Priority, 0, 5);
            ProgressSlider.Value = Math.Round(t.PercentDone * 100);
            ColorView.SelectedItem = ColorView.Items.OfType<GridViewItem>().FirstOrDefault(i => string.Equals(i.Tag as string, t.HexColor, StringComparison.OrdinalIgnoreCase));
            UpdateStatic(t);
        }
        finally { _loading = false; }
    }

    /// <summary>Parts that are re-rendered after every edit (cheap).</summary>
    private void UpdateStatic(TaskItem t)
    {
        IdentifierText.Text = t.Identifier;
        FavoriteToggle.IsChecked = t.IsFavorite;
        FavoriteIcon.Glyph = t.IsFavorite ? "" : "";
        FavoriteIcon.Foreground = t.IsFavorite ? Palette.Brush(Windows.UI.Color.FromArgb(255, 0xFF, 0xB3, 0x00)) : Palette.Secondary;
        DoneRing.Stroke = t.Done ? Palette.Accent : Palette.Priority(t.Priority) is { } c ? Palette.Brush(c) : Palette.Outline;
        DoneRing.Fill = t.Done ? Palette.Accent : null;
        DoneCheck.Visibility = t.Done ? Visibility.Visible : Visibility.Collapsed;
        ProgressText.Text = $"{Math.Round(t.PercentDone * 100)} %";
        var hasDue = t.DueDate is not null;
        foreach (var item in new[] { RemAtDue, Rem15, Rem60, RemDay }) item.IsEnabled = hasDue;

        RemindersPanel.Children.Clear();
        for (var i = 0; i < t.Reminders.Count; i++)
        {
            var index = i;
            var r = t.Reminders[i];
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock { Text = ReminderText(r, t), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
            var remove = new Button { Content = new FontIcon { Glyph = "", FontSize = 10 }, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderThickness = new Thickness(0) };
            remove.Click += (_, _) => Edit(x => x with { Reminders = x.Reminders.Where((_, j) => j != index).ToList() });
            Grid.SetColumn(remove, 1);
            row.Children.Add(remove);
            RemindersPanel.Children.Add(row);
        }

        LabelsView.Items.Clear();
        foreach (var l in t.Labels)
        {
            var chip = new Button
            {
                Padding = new Thickness(8, 2, 6, 2),
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush((Palette.Parse(l.HexColor) ?? Windows.UI.Color.FromArgb(255, 0x60, 0x60, 0x70)) with { A = 45 }),
                BorderThickness = new Thickness(0),
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 6,
                    Children = { new TextBlock { Text = l.Title, FontSize = 12 }, new FontIcon { Glyph = "", FontSize = 9 } },
                },
            };
            chip.Click += (_, _) => Edit(x => x with { Labels = x.Labels.Where(y => y.Id != l.Id || y.Title != l.Title).ToList() });
            LabelsView.Items.Add(chip);
        }

        var footer = new List<string>();
        if (t.Created is { } created) footer.Add(L.F("created_at", L.Friendly(created)));
        if (t.Updated is { } updated) footer.Add(L.F("updated_at", L.Friendly(updated)));
        if (t.HasPendingChanges) footer.Add(L.S("not_synced_yet"));
        FooterText.Text = string.Join("\n", footer);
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

    // ---- online data ----------------------------------------------------------------------

    private async Task LoadOnlineAsync(long id)
    {
        _onlineCts?.Cancel();
        _onlineCts = new CancellationTokenSource();
        var ct = _onlineCts.Token;
        CommentsHeader.Text = L.F("comments_count", 0);
        AttachmentsHeader.Text = L.F("attachments_count", 0);
        CommentsPanel.Children.Clear();
        AttachmentsPanel.Children.Clear();
        if (id <= 0 || _app.Client() is not { } api) return;
        OnlineProgress.Visibility = Visibility.Visible;
        try
        {
            var taskJson = api.TaskAsync(id, ct);
            var comments = api.CommentsAsync(id, ct);
            var attachments = api.AttachmentsAsync(id, ct);
            try { _app.Repo.ApplyServerTask(Mapping.ToTask(await taskJson)); } catch (Exception) { }
            try { RenderComments(id, await comments); } catch (Exception) { }
            try { RenderAttachments(id, await attachments); } catch (Exception) { }
        }
        finally
        {
            if (!ct.IsCancellationRequested) OnlineProgress.Visibility = Visibility.Collapsed;
        }
    }

    private void RenderComments(long taskId, List<CommentDto> comments)
    {
        CommentsHeader.Text = L.F("comments_count", comments.Count);
        CommentsPanel.Children.Clear();
        foreach (var c in comments.OrderBy(c => c.Created))
        {
            var card = new Border { Style = (Style)Application.Current.Resources["CardBorderStyle"], Padding = new Thickness(12, 8, 12, 8) };
            var panel = new StackPanel { Spacing = 2 };
            var header = new Grid();
            header.Children.Add(new TextBlock { Text = c.Author?.DisplayName ?? "", Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] });
            header.Children.Add(new TextBlock
            {
                Text = Dates.Parse(c.Created) is { } d ? L.Friendly(d) : "",
                Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                HorizontalAlignment = HorizontalAlignment.Right,
                Foreground = Palette.Secondary,
            });
            panel.Children.Add(header);
            panel.Children.Add(new TextBlock { Text = HtmlText.ToPlain(c.Comment), TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true });
            if (c.Author?.Username == _app.Settings.Session?.Username)
            {
                var del = new HyperlinkButton { Content = L.S("delete"), Padding = new Thickness(0), FontSize = 12 };
                del.Click += async (_, _) =>
                {
                    try { await _app.Client()!.DeleteCommentAsync(taskId, c.Id); RenderComments(taskId, comments.Where(x => x.Id != c.Id).ToList()); }
                    catch (Exception) { }
                };
                panel.Children.Add(del);
            }
            card.Child = panel;
            CommentsPanel.Children.Add(card);
        }
    }

    private void RenderAttachments(long taskId, List<AttachmentDto> attachments)
    {
        AttachmentsHeader.Text = L.F("attachments_count", attachments.Count);
        AttachmentsPanel.Children.Clear();
        foreach (var a in attachments)
        {
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new FontIcon { Glyph = "", FontSize = 16, Foreground = Palette.Accent });
            var open = new HyperlinkButton { Content = $"{a.File.Name}  ({Size(a.File.Size)})", Padding = new Thickness(0) };
            open.Click += async (_, _) => await OpenAttachmentAsync(a);
            Grid.SetColumn(open, 1);
            row.Children.Add(open);
            var del = new Button { Content = new FontIcon { Glyph = "", FontSize = 12 }, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderThickness = new Thickness(0) };
            del.Click += async (_, _) =>
            {
                try { await _app.Client()!.DeleteAttachmentAsync(taskId, a.Id); RenderAttachments(taskId, attachments.Where(x => x.Id != a.Id).ToList()); }
                catch (Exception) { }
            };
            Grid.SetColumn(del, 2);
            row.Children.Add(del);
            AttachmentsPanel.Children.Add(row);
        }
    }

    private static string Size(long bytes) => bytes switch
    {
        >= 1_048_576 => $"{bytes / 1_048_576.0:0.0} MB",
        >= 1024 => $"{bytes / 1024.0:0} KB",
        _ => $"{bytes} B",
    };

    private async Task OpenAttachmentAsync(AttachmentDto a)
    {
        if (_app.Client() is not { } api) return;
        try
        {
            var dir = Path.Combine(Path.GetTempPath(), "Taskunja", "attachments");
            Directory.CreateDirectory(dir);
            var safe = string.Concat(a.File.Name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
            var path = Path.Combine(dir, $"{a.Id}_{safe}");
            if (!File.Exists(path) || new FileInfo(path).Length != a.File.Size)
            {
                await using var fs = File.Create(path);
                await api.DownloadAttachmentAsync(a.TaskId, a.Id, fs);
            }
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception) { }
    }

    // ---- event handlers -------------------------------------------------------------------

    private void Title_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(TitleBox.Text)) Edit(t => t with { Title = TitleBox.Text.Trim() });
    }

    private void Description_TextChanged(object sender, TextChangedEventArgs e)
    {
        // "- " at the start of a line becomes a bullet, Enter continues the list.
        var typed = HtmlText.Normalize(DescriptionBox.Text);
        var (text, cursor) = HtmlText.FormatInput(_descriptionText, typed, DescriptionBox.SelectionStart);
        _descriptionText = text; // set first: changing the text below raises this event again
        if (text != typed)
        {
            DescriptionBox.Text = text;
            DescriptionBox.SelectionStart = Math.Min(cursor, DescriptionBox.Text.Length);
        }
        // Only rewrite the (HTML) description when the visible text really changed.
        if (_draft is null || text == HtmlText.ToPlain(_draft.Description)) return;
        Edit(t => t with { Description = HtmlText.FromPlain(text) });
    }

    private void Done_Click(object sender, RoutedEventArgs e)
    {
        if (_draft is { Done: false }) _app.Sounds.TaskDone();
        Edit(t => t with { Done = !t.Done, DoneAt = t.Done ? null : DateTimeOffset.Now });
    }

    private void Favorite_Click(object sender, RoutedEventArgs e) => Edit(t => t with { IsFavorite = !t.IsFavorite });

    private void Project_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ProjectBox.SelectedItem is ComboBoxItem { Tag: long id }) Edit(t => t with { ProjectId = id, BucketId = 0 });
    }

    private void Date_Changed(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args) => DatesFromPickers();
    private void Time_Changed(TimePicker sender, TimePickerSelectedValueChangedEventArgs args) => DatesFromPickers();

    private void DatesFromPickers()
    {
        var h = _app.Settings.Current.DefaultHour;
        Edit(t => t with
        {
            DueDate = Combine(DueDate, DueTime, h),
            StartDate = Combine(StartDate, StartTime, h),
            EndDate = Combine(EndDate, EndTime, h),
        });
    }

    private void ClearDue_Click(object sender, RoutedEventArgs e) { DueDate.Date = null; DueTime.SelectedTime = null; DatesFromPickers(); }
    private void ClearStart_Click(object sender, RoutedEventArgs e) { StartDate.Date = null; StartTime.SelectedTime = null; DatesFromPickers(); }
    private void ClearEnd_Click(object sender, RoutedEventArgs e) { EndDate.Date = null; EndTime.SelectedTime = null; DatesFromPickers(); }

    private void AddRelativeReminder_Click(object sender, RoutedEventArgs e)
    {
        var seconds = long.Parse((string)((FrameworkElement)sender).Tag);
        Edit(t => t with { Reminders = [.. t.Reminders, new Reminder(RelativePeriod: seconds, RelativeTo: "due_date")] });
    }

    private void CustomReminder_Click(object sender, RoutedEventArgs e)
    {
        var start = _draft?.DueDate ?? DateTimeOffset.Now.AddHours(1);
        SetPicker(ReminderDate, ReminderTime, start);
        CustomReminderRow.Visibility = Visibility.Visible;
    }

    private void AddCustomReminder_Click(object sender, RoutedEventArgs e)
    {
        if (Combine(ReminderDate, ReminderTime, _app.Settings.Current.DefaultHour) is { } at)
            Edit(t => t with { Reminders = [.. t.Reminders, new Reminder(Absolute: at)] });
        CustomReminderRow.Visibility = Visibility.Collapsed;
    }

    private void Repeat_Changed(object sender, SelectionChangedEventArgs e)
    {
        var i = RepeatBox.SelectedIndex;
        if (i < 0) return;
        var custom = i == RepeatOptions.Length - 1;
        CustomRepeatRow.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        var (seconds, mode, _) = RepeatOptions[i];
        if (custom) seconds = (long)Math.Max(1, double.IsNaN(RepeatDays.Value) ? 1 : RepeatDays.Value) * 86_400;
        FromDoneBox.Visibility = seconds > 0 ? Visibility.Visible : Visibility.Collapsed;
        var fromDone = FromDoneBox.IsChecked == true && seconds > 0;
        Edit(t => t with
        {
            RepeatAfter = seconds,
            RepeatMode = mode == 1 ? 1 : fromDone ? 2 : 0,
            DueDate = t.DueDate ?? (seconds > 0 || mode == 1 ? DateTimeOffset.Now : null),
        });
    }

    private void RepeatDays_Changed(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (RepeatBox.SelectedIndex == RepeatOptions.Length - 1) Repeat_Changed(sender, null!);
    }

    private void FromDone_Click(object sender, RoutedEventArgs e) => Repeat_Changed(sender, null!);

    private void Priority_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (PriorityButtons.SelectedIndex >= 0) Edit(t => t with { Priority = PriorityButtons.SelectedIndex });
    }

    private void Progress_Changed(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e) =>
        Edit(t => t with { PercentDone = Math.Round(e.NewValue) / 100.0 });

    private void Color_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ColorView.SelectedItem is GridViewItem { Tag: string hex }) Edit(t => t with { HexColor = hex });
    }

    private void LabelSearch_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
        var q = sender.Text.Trim();
        var current = _draft?.Labels.Select(l => l.Id).ToHashSet() ?? [];
        var matches = _app.Repo.Labels().Where(l => !current.Contains(l.Id) && (q.Length == 0 || l.Title.Contains(q, StringComparison.CurrentCultureIgnoreCase))).Select(l => l.Title).Take(8).ToList();
        if (q.Length > 0 && !matches.Any(m => m.Equals(q, StringComparison.CurrentCultureIgnoreCase))) matches.Add(L.F("create_label", q));
        sender.ItemsSource = matches;
    }

    private void LabelSearch_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var text = (args.ChosenSuggestion as string ?? sender.Text).Trim();
        var createPrefix = L.F("create_label", "");
        var q = sender.Text.Trim();
        if (text.Length == 0) return;
        var existing = _app.Repo.Labels().FirstOrDefault(l => l.Title.Equals(text, StringComparison.CurrentCultureIgnoreCase));
        // Unknown labels get id 0 and are created on the server during the next sync.
        var label = existing is not null ? new LabelRef(existing.Id, existing.Title, existing.HexColor) : new LabelRef(0, q.Length > 0 ? q : text.Replace(createPrefix, ""));
        Edit(t => t.Labels.Any(l => l.Title.Equals(label.Title, StringComparison.CurrentCultureIgnoreCase)) ? t : t with { Labels = [.. t.Labels, label] });
        sender.Text = "";
    }

    private async void AddAttachment_Click(object sender, RoutedEventArgs e)
    {
        if (_draft is not { Id: > 0 } t || _app.Client() is not { } api) return;
        var picker = new Windows.Storage.Pickers.FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.Current!.Window));
        picker.FileTypeFilter.Add("*");
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;
        OnlineProgress.Visibility = Visibility.Visible;
        try
        {
            await using (var stream = File.OpenRead(file.Path))
                await api.UploadAttachmentAsync(t.Id, file.Name, stream, file.ContentType);
            RenderAttachments(t.Id, await api.AttachmentsAsync(t.Id));
        }
        catch (Exception) { }
        finally { OnlineProgress.Visibility = Visibility.Collapsed; }
    }

    private async void SendComment_Click(object sender, RoutedEventArgs e)
    {
        var text = CommentBox.Text.Trim();
        if (text.Length == 0 || _draft is not { Id: > 0 } t || _app.Client() is not { } api) return;
        try
        {
            await api.AddCommentAsync(t.Id, HtmlText.FromPlain(text));
            CommentBox.Text = "";
            RenderComments(t.Id, await api.CommentsAsync(t.Id));
        }
        catch (Exception) { }
    }

    private void OpenBrowser_Click(object sender, RoutedEventArgs e)
    {
        if (_draft is not { Id: > 0 } t || _app.Settings.Session is not { } s) return;
        Process.Start(new ProcessStartInfo($"{VikunjaClient.FrontendUrl(s.ApiUrl)}/tasks/{t.Id}") { UseShellExecute = true });
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (_draft is not { } t) return;
        var text = t.Title + (t.DueDate is { } d ? "\n" + L.Friendly(d) : "") + (t.Description.Length > 0 ? "\n\n" + HtmlText.ToPlain(t.Description) : "");
        var package = new DataPackage();
        package.SetText(text);
        Clipboard.SetContent(package);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_draft is not { } t) return;
        _saveTimer.Stop();
        _dirty = false;
        _app.Repo.Delete(t.Id);
        _draft = null;
        Placeholder.Visibility = Visibility.Visible;
        Scroller.Visibility = Visibility.Collapsed;
        Deleted?.Invoke(t);
        CloseRequested?.Invoke();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();
}
