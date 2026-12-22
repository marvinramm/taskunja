using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Taskunja.App.Controls;
using Taskunja.App.Services;
using Taskunja.Core.Logic;

namespace Taskunja.App.Views;

/// <summary>Quick Add Magic input with a live preview of the recognised date, project, labels and priority.</summary>
public sealed class QuickAddBox : UserControl
{
    private readonly AppServices _app = AppServices.Instance;
    private readonly TextBox _input;
    private readonly Button _add, _project;
    private readonly WrapPanel _chips;
    private long _projectId;

    /// <summary>Raised with the created task id.</summary>
    public event Action<long>? Created;

    /// <summary>Project preselected when a project view is open.</summary>
    public long ProjectId
    {
        get => _projectId;
        set { _projectId = value; UpdatePreview(); }
    }

    internal TextBox Input => _input;

    public QuickAddBox()
    {
        _input = new TextBox { PlaceholderText = L.S("quick_add_hint") };
        AutomationProperties.SetName(_input, L.S("new_task"));
        _input.TextChanged += (_, _) => UpdatePreview();
        _input.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Submit();
        };
        _add = new Button { Content = new Icon("add"), IsEnabled = false, VerticalAlignment = VerticalAlignment.Stretch }.Cls("accent").Tip(L.S("add"));
        _add.Click += (_, _) => Submit();

        // Filled when opened – not on every keystroke.
        var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            foreach (var p in _app.Repo.Projects().Where(p => p.Id > 0).OrderBy(p => p.Position))
                menu.Items.Add(Ui.Item(p.Title, "folder", () => { _projectId = p.Id; UpdatePreview(); }));
        };
        _project = new Button { Flyout = menu, Padding = new Thickness(8, 3), FontSize = 12 };
        _chips = new WrapPanel { ItemSpacing = 6, LineSpacing = 6, IsVisible = false };
        Content = Ui.Col(8, Ui.Columns("*,Auto", 8, _input, _add), _chips);
    }

    public void FocusInput(string? prefill = null)
    {
        if (prefill is not null)
        {
            _input.Text = prefill;
            _input.CaretIndex = prefill.Length;
        }
        _input.Focus(NavigationMethod.Tab);
    }

    private long EffectiveProject(QuickAddParser.Result parsed)
    {
        var projects = _app.Repo.Projects().Where(p => p.Id > 0).ToList();
        if (parsed.Project is { } name && projects.FirstOrDefault(p => p.Title.Equals(name, StringComparison.CurrentCultureIgnoreCase)) is { } named) return named.Id;
        if (_projectId > 0) return _projectId;
        var def = _app.Settings.Current.DefaultProjectId;
        return projects.Any(p => p.Id == def) ? def : projects.FirstOrDefault()?.Id ?? 0;
    }

    private void UpdatePreview()
    {
        var text = _input.Text ?? "";
        var empty = string.IsNullOrWhiteSpace(text);
        _add.IsEnabled = _chips.IsVisible = !empty;
        _chips.Children.Clear();
        if (empty) return;

        var parsed = QuickAddParser.Parse(text, defaultTime: new TimeOnly(_app.Settings.Current.DefaultHour, 0));
        _project.Content = Ui.Row(5, new Icon("folder", 13), Ui.Text(_app.Repo.GetProject(EffectiveProject(parsed))?.Title ?? L.S("default_project")));
        _chips.Children.Add(_project);

        void Chip(string icon, string label) =>
            _chips.Children.Add(new Border { Child = Ui.Row(4, new Icon(icon, 13), new TextBlock { Text = label, FontSize = 12 }) }.Cls("chip"));
        if (parsed.DueDate is { } due) Chip("calendar_day", L.Friendly(new DateTimeOffset(due)));
        if (parsed.RepeatAfterSeconds > 0 || parsed.RepeatMode == 1) Chip("arrow_repeat_all", L.S("repeating"));
        if (parsed.Priority > 0) Chip("flag", "!" + parsed.Priority);
        foreach (var l in parsed.Labels ?? []) Chip("tag", l);
        _chips.Children.Add(new Icon("info", 15) { Margin = new Thickness(2, 0) }.Cls("muted").Tip(L.S("quick_add_help")));
    }

    internal void Submit()
    {
        var text = (_input.Text ?? "").Trim();
        if (text.Length == 0) return;
        try
        {
            var id = _app.Repo.QuickAdd(text, EffectiveProject(QuickAddParser.Parse(text)));
            _input.Text = "";
            Created?.Invoke(id);
        }
        catch (InvalidOperationException) { /* no project yet – sync first */ }
    }
}
