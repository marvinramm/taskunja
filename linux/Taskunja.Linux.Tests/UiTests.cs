using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Taskunja.App;
using Taskunja.App.Controls;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;
using Taskunja.App.Views;
using Taskunja.Core;

namespace Taskunja.Linux.Tests;

/// <summary>Drives the real main window with the sample data.</summary>
public class UiTests : IDisposable
{
    private static AppServices App => AppServices.Instance;
    private readonly MainWindow _window;
    private ShellView Shell => _window.Shell!;

    public UiTests()
    {
        // Fresh sample data for every test
        App.Settings.Update(s => { s.ProjectViews.Clear(); s.DoneSound = false; });
        App.Repo.ClearAll();
        DemoData.Seed(App.Store, App.Settings);
        App.Repo.Load();
        KanbanView.ClearCache();
        _window = new MainWindow { Width = 1280, Height = 860 };
        _window.Show();
        Settle();
    }

    public void Dispose() => _window.Shutdown();

    private void Settle()
    {
        Dispatcher.UIThread.RunJobs();
        if (_window.Shell is { } shell) shell.RefreshAll();
        Dispatcher.UIThread.RunJobs();
    }

    private static TaskItem Task(long id) => App.Repo.Get(id)!;
    private TaskRow Row(long id) => Shell.Vm.Rows.OfType<TaskRow>().First(r => r.Id == id);

    [AvaloniaFact]
    public void Every_view_opens_with_its_tasks()
    {
        foreach (var (tag, id) in new[] { ("today", 103L), ("upcoming", 107L), ("all", 116L), ("favorites", 115L), ("p:3", 109L), ("l:5", 105L) })
        {
            Shell.Navigate(tag);
            Settle();
            Assert.Equal(tag, Shell.CurrentTag);
            Assert.Contains(Shell.Vm.Rows, r => r is TaskRow t && t.Id == id);
            Assert.NotEmpty(Shell.TaskList.GetVisualDescendants().OfType<TaskRowView>());
        }
        Shell.Navigate("settings");
        Settle();
        Assert.NotEmpty(_window.GetVisualDescendants().OfType<SettingsView>());
        Shell.Navigate("p:999"); // deleted project
        Assert.Equal("today", Shell.CurrentTag);
    }

    [AvaloniaFact]
    public void Quick_add_creates_a_task_with_everything_recognised()
    {
        Shell.QuickAdd.Input.Text = "Buy cake tomorrow 6pm *errands +Shopping !3";
        Shell.QuickAdd.FocusInput();
        _window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
        Settle();
        var t = App.Repo.Tasks().Single(t => t.Title == "Buy cake");
        Assert.Equal((4L, 3, "errands"), (t.ProjectId, t.Priority, t.Labels.Single().Title));
        Assert.Equal(DateTime.Now.Date.AddDays(1).AddHours(18), t.DueDate!.Value.LocalDateTime);
        Assert.Equal("", Shell.QuickAdd.Input.Text);
    }

    [AvaloniaFact]
    public void Done_and_undo()
    {
        Shell.ToggleDone(Row(104));
        Settle();
        Assert.True(Task(104).Done);
        Assert.DoesNotContain(Shell.Vm.Rows, r => r is TaskRow { Id: 104 });
        var undo = _window.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == L.S("undo") && b.IsEffectivelyVisible);
        undo.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Settle();
        Assert.False(Task(104).Done);
    }

    [AvaloniaFact]
    public void Keyboard_space_and_delete_work_on_the_selected_row()
    {
        Shell.TaskList.SelectedItem = Row(104);
        Shell.TaskList.ContainerFromItem(Row(104))!.Focus();
        _window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        Assert.True(Task(104).Done);
        Settle();
        Shell.TaskList.SelectedItem = Row(105);
        Shell.TaskList.ContainerFromItem(Row(105))!.Focus();
        _window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
        Assert.True(Task(105).PendingDelete);
        _window.KeyPress(Key.D2, RawInputModifiers.Control, PhysicalKey.Digit2, "2");
        Assert.Equal("upcoming", Shell.CurrentTag);
    }

    [AvaloniaFact]
    public void Opening_a_task_changes_nothing()
    {
        foreach (var before in App.Repo.Tasks())
        {
            Shell.OpenDetail(before.Id);
            Settle();
            Shell.CloseDetail();
            Assert.Equal(before, Task(before.Id));
        }
    }

    [AvaloniaFact]
    public void Details_are_saved_when_closed()
    {
        Shell.OpenDetail(116);
        Shell.Detail.TitleBox.Text = "Clean the drive";
        Shell.Detail.Description.Text = "first line";
        Shell.Detail.AddLabel("brand new");
        Shell.Detail.AddLabel("IDEAS");
        Dispatcher.UIThread.RunJobs();
        Shell.CloseDetail();
        var t = Task(116);
        Assert.Equal("Clean the drive", t.Title);
        Assert.Contains("first line", t.Description);
        Assert.Equal([(0L, "brand new"), (3L, "ideas")], t.Labels.Select(l => (l.Id, l.Title)));
        Assert.True(t is { Dirty: true, LabelsDirty: true });
    }

    [AvaloniaFact]
    public void Typing_is_not_lost_when_a_sync_refreshes_the_open_task()
    {
        Shell.OpenDetail(116);
        Shell.Detail.TitleBox.Text = "New title";
        Dispatcher.UIThread.RunJobs();
        App.Repo.ApplyServerTask(Task(116) with { Title = "From server" });
        Settle();
        Assert.Equal("New title", Shell.Detail.TitleBox.Text);
    }

    [AvaloniaFact]
    public async Task Kanban_moves_cards()
    {
        Shell.Navigate("p:2");
        Shell.SetMode("Kanban");
        Settle();
        Assert.Equal(4, Shell.Kanban.Buckets.Count);
        var card = Shell.Kanban.Buckets[0].Tasks[0].Id;
        await Shell.Kanban.MoveAsync(card, -4);
        Assert.Contains(Shell.Kanban.Buckets[3].Tasks, t => t.Id == card);
        Shell.Navigate("today");
        Shell.Navigate("p:2");
        Assert.True(Shell.Kanban.IsVisible); // the project remembers its view
    }

    [AvaloniaFact]
    public void Calendar_reschedules_and_keeps_the_time()
    {
        Shell.Navigate("calendar");
        Settle();
        Assert.True(Shell.Calendar.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("cell")) >= 28);
        var day = DateOnly.FromDateTime(DateTime.Now).AddDays(3);
        Shell.Calendar.MoveTo(104, day);
        Assert.Equal(day.ToDateTime(new TimeOnly(18, 0)), Task(104).DueDate!.Value.LocalDateTime);

        var trip = Task(117); // range without due date
        Shell.Calendar.MoveTo(117, DateOnly.FromDateTime(trip.StartDate!.Value.LocalDateTime).AddDays(2));
        Assert.Equal(trip.EndDate!.Value.AddDays(2), Task(117).EndDate);
        Shell.Calendar.ShowWeek(day);
        Shell.Calendar.Create("Dentist", day);
        Settle();
        Assert.Equal(day, DateOnly.FromDateTime(App.Repo.Tasks().Single(t => t.Title == "Dentist").DueDate!.Value.LocalDateTime));
    }

    [AvaloniaFact]
    public void Search_finds_and_clearing_returns_to_today()
    {
        Shell.Search.Text = "lisbon";
        Settle();
        Assert.Contains(Shell.Vm.Rows, r => r is TaskRow { Id: 108 });
        Shell.Search.Text = "";
        Settle();
        Assert.Equal("today", Shell.CurrentTag);
    }

    [AvaloniaFact]
    public async Task Dialog_answers_enter_and_escape()
    {
        var box = new TextBox();
        var answer = _window.Dialogs.PromptAsync("Title", box, box, "OK");
        Dispatcher.UIThread.RunJobs();
        Assert.True(box.IsFocused);
        box.Text = " Name ";
        _window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
        Assert.Equal("Name", await answer);
        var confirm = _window.Dialogs.ConfirmAsync("Delete?", "Really?", "Delete");
        Dispatcher.UIThread.RunJobs();
        _window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.False(await confirm);
    }

    [AvaloniaFact]
    public void Theme_change_keeps_the_view()
    {
        Shell.Navigate("p:3");
        Application("dark");
        Assert.True(Palette.Dark);
        Assert.Equal("p:3", Shell.CurrentTag);
        Application("light");
        Assert.False(Palette.Dark);

        static void Application(string theme)
        {
            App.Settings.Update(s => s.Theme = theme);
            Taskunja.App.App.Current!.ApplyTheme();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void Reminder_buttons_change_the_task()
    {
        App.Reminders.Handle("snooze15", 107);
        Assert.Contains(App.Reminders.Upcoming(), u => u.Task.Id == 107 && Math.Abs((u.At - DateTimeOffset.Now).TotalMinutes - 15) < 1);
        App.Reminders.Handle("done", 107);
        Assert.True(Task(107).Done);
    }
}
