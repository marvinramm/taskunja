using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Taskunja.App.Services;
using Taskunja.Core.Logic;

namespace Taskunja.App.Views;

/// <summary>Quick Add Magic input with a live preview of the recognised date, project, labels and priority.</summary>
public sealed partial class QuickAddBox : UserControl
{
    private readonly AppServices _app = AppServices.Instance;
    private long _projectId;

    /// <summary>Raised with the created task id.</summary>
    public event Action<long>? Created;

    /// <summary>Project preselected when a project view is open.</summary>
    public long ProjectId
    {
        get => _projectId;
        set { _projectId = value; UpdatePreview(); }
    }

    public QuickAddBox()
    {
        InitializeComponent();
        // Built lazily when opened – not on every keystroke.
        ProjectMenu.Opening += (_, _) =>
        {
            ProjectMenu.Items.Clear();
            foreach (var p in _app.Repo.Projects().Where(p => p.Id > 0).OrderBy(p => p.Position))
            {
                var item = new MenuFlyoutItem { Text = p.Title, Tag = p.Id };
                item.Click += (s, _) => { _projectId = (long)((MenuFlyoutItem)s).Tag; UpdatePreview(); };
                ProjectMenu.Items.Add(item);
            }
        };
    }

    public void FocusInput(string? prefill = null)
    {
        if (prefill is not null)
        {
            Input.Text = prefill;
            Input.SelectionStart = prefill.Length;
        }
        Input.Focus(FocusState.Keyboard);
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
        var text = Input.Text;
        AddButton.IsEnabled = !string.IsNullOrWhiteSpace(text);
        Chips.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
        if (Chips.Visibility == Visibility.Collapsed) return;

        var parsed = QuickAddParser.Parse(text, defaultTime: new TimeOnly(_app.Settings.Current.DefaultHour, 0));
        var projectId = EffectiveProject(parsed);
        ProjectButton.Content = "📁 " + (_app.Repo.GetProject(projectId)?.Title ?? L.S("default_project"));

        ParsedChips.Children.Clear();
        void Chip(string glyph, string label)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            panel.Children.Add(new FontIcon { Glyph = glyph, FontSize = 12 });
            panel.Children.Add(new TextBlock { Text = label, FontSize = 12 });
            ParsedChips.Children.Add(new Border
            {
                Child = panel,
                Padding = new Thickness(8, 3, 8, 3),
                CornerRadius = new CornerRadius(12),
                Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AccentFillColorSecondaryBrush"],
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        if (parsed.DueDate is { } due) Chip("", L.Friendly(new DateTimeOffset(due)));
        if (parsed.RepeatAfterSeconds > 0 || parsed.RepeatMode == 1) Chip("", L.S("repeating"));
        if (parsed.Priority > 0) Chip("", "!" + parsed.Priority);
        foreach (var l in parsed.Labels ?? []) Chip("", l);
    }

    private void Input_TextChanged(object sender, TextChangedEventArgs e) => UpdatePreview();

    private void Input_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            e.Handled = true;
            Submit();
        }
    }

    private void Add_Click(object sender, RoutedEventArgs e) => Submit();

    private void Submit()
    {
        var text = Input.Text.Trim();
        if (text.Length == 0) return;
        try
        {
            var parsed = QuickAddParser.Parse(text);
            var id = _app.Repo.QuickAdd(text, EffectiveProject(parsed));
            Input.Text = "";
            Created?.Invoke(id);
        }
        catch (InvalidOperationException) { /* no project yet – sync first */ }
    }
}
