using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Taskunja.App.Services;
using Taskunja.Core;
using Taskunja.Core.Logic;
using Windows.UI;

namespace Taskunja.App.ViewModels;

public abstract partial class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }

    /// <summary>Refreshes every x:Bind binding of this object.</summary>
    protected void RaiseAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    protected void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public static class Palette
{
    private static readonly Dictionary<string, SolidColorBrush> Cache = [];

    public static Color? Parse(string? hex)
    {
        var h = hex?.TrimStart('#');
        if (h is null || h.Length != 6) return null;
        try
        {
            return Color.FromArgb(255, Convert.ToByte(h[..2], 16), Convert.ToByte(h[2..4], 16), Convert.ToByte(h[4..], 16));
        }
        catch (FormatException) { return null; }
    }

    public static SolidColorBrush Brush(Color c)
    {
        var key = c.ToString();
        if (!Cache.TryGetValue(key, out var b)) Cache[key] = b = new SolidColorBrush(c);
        return b;
    }

    public static SolidColorBrush? Brush(string? hex) => Parse(hex) is { } c ? Brush(c) : null;

    public static readonly Color Overdue = Color.FromArgb(255, 0xE5, 0x39, 0x35);
    public static Color? Priority(int p) => p switch
    {
        >= 4 => Color.FromArgb(255, 0xE5, 0x39, 0x35),
        3 => Color.FromArgb(255, 0xFB, 0x8C, 0x00),
        2 => Color.FromArgb(255, 0xF9, 0xA8, 0x25),
        1 => Color.FromArgb(255, 0x43, 0xA0, 0x47),
        _ => null,
    };

    public static readonly string[] Swatches = ["e53935", "fb8c00", "fdd835", "43a047", "00897b", "039be5", "4f46e5", "8e24aa", "d81b60", "6d4c41", "546e7a"];

    /// <summary>Theme the window actually uses (set by MainWindow). Code-created brushes must follow it.</summary>
    public static bool Dark { get; set; }

    private static readonly Windows.UI.ViewManagement.UISettings UiSettings = new();

    // Windows 11 text / stroke colors for both themes
    public static Brush Secondary => Brush(Dark ? Color.FromArgb(0xC5, 255, 255, 255) : Color.FromArgb(0x9E, 0, 0, 0));
    public static Brush Outline => Brush(Dark ? Color.FromArgb(0x8B, 255, 255, 255) : Color.FromArgb(0x72, 0, 0, 0));
    public static Brush Accent => Brush(UiSettings.GetColorValue(Dark
        ? Windows.UI.ViewManagement.UIColorType.AccentLight2
        : Windows.UI.ViewManagement.UIColorType.AccentDark1));
}

public abstract partial class RowBase : Observable
{
    public abstract string Key { get; }
}

public sealed partial class HeaderRow(string key, string text, Brush? brush = null) : RowBase
{
    public override string Key { get; } = "h:" + key;
    public string Text { get; set; } = text;
    public Brush Brush { get; } = brush ?? Palette.Accent;
}

public sealed partial class LabelChipVM(LabelRef label)
{
    public string Title { get; } = label.Title;
    public SolidColorBrush Foreground { get; } = Palette.Brush(label.HexColor) ?? Palette.Brush(Color.FromArgb(255, 0x60, 0x60, 0x70));
    public SolidColorBrush Background { get; } = Palette.Brush(((Palette.Parse(label.HexColor) ?? Color.FromArgb(255, 0x60, 0x60, 0x70)) with { A = 40 }));
}

/// <summary>A task in a list. Instances are reused across refreshes (keyed by id) so updates are cheap.</summary>
public sealed partial class TaskRow : RowBase
{
    public TaskItem Task { get; private set; } = null!;
    private Project? _project;
    private bool _showProject;

    public override string Key => "t:" + Task.Id;
    public long Id => Task.Id;

    public TaskRow(TaskItem task, Project? project, bool showProject) => Update(task, project, showProject, force: true);

    public void Update(TaskItem task, Project? project, bool showProject, bool force = false)
    {
        if (!force && task.Equals(Task) && Equals(project, _project) && showProject == _showProject && task.SyncStamp == Task.SyncStamp) return;
        Task = task;
        _project = project;
        _showProject = showProject;
        Labels = task.Labels.Select(l => new LabelChipVM(l)).ToList();
        RaiseAll();
    }

    public string Title => Task.Title;
    public bool IsDone => Task.Done;
    public double TitleOpacity => Task.Done ? 0.55 : 1.0;
    public Windows.UI.Text.TextDecorations TitleDecorations => Task.Done ? Windows.UI.Text.TextDecorations.Strikethrough : Windows.UI.Text.TextDecorations.None;
    public Windows.UI.Text.FontWeight TitleWeight => Task.Priority >= 3 ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;

    public Brush RingBrush => Task.Done ? Palette.Accent : Palette.Priority(Task.Priority) is { } c ? Palette.Brush(c) : Palette.Outline;
    public Brush FillBrush => Task.Done ? Palette.Accent : Palette.Brush(Colors.Transparent);
    public Visibility CheckVisibility => Task.Done ? Visibility.Visible : Visibility.Collapsed;

    public bool IsOverdue => !Task.Done && Task.DueDate < DateTimeOffset.Now;
    public string DueText => Task.DueDate is { } d ? L.Friendly(d) : "";
    public Visibility DueVisibility => Task.DueDate is null ? Visibility.Collapsed : Visibility.Visible;
    public Brush DueBrush => IsOverdue ? Palette.Brush(Palette.Overdue) : Palette.Secondary;

    public Brush ColorBrush => Palette.Brush(Task.HexColor) ?? Palette.Secondary;
    public Visibility ColorVisibility => Palette.Parse(Task.HexColor) is null ? Visibility.Collapsed : Visibility.Visible;
    public Visibility DescriptionVisibility => HtmlText.HasText(Task.Description) ? Visibility.Visible : Visibility.Collapsed;
    public Visibility RepeatVisibility => Task.IsRepeating ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ReminderVisibility => Task.Reminders.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    public string CommentText => Task.CommentCount.ToString();
    public Visibility CommentVisibility => Task.CommentCount > 0 ? Visibility.Visible : Visibility.Collapsed;
    public string AttachmentText => Task.AttachmentCount.ToString();
    public Visibility AttachmentVisibility => Task.AttachmentCount > 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility FavoriteVisibility => Task.IsFavorite ? Visibility.Visible : Visibility.Collapsed;
    public Visibility UnsyncedVisibility => Task.HasPendingChanges ? Visibility.Visible : Visibility.Collapsed;

    public List<LabelChipVM> Labels { get; private set; } = [];
    public Visibility LabelsVisibility => Task.Labels.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public string ProjectName => _showProject ? _project?.Title ?? "" : "";
    public Visibility ProjectVisibility => _showProject && _project is not null ? Visibility.Visible : Visibility.Collapsed;
    public Brush ProjectBrush => Palette.Brush(_project?.HexColor) ?? Palette.Secondary;

    public double Progress => Task.PercentDone * 100;
    public Visibility ProgressVisibility => HasProgress ? Visibility.Visible : Visibility.Collapsed;
    /// <summary>Used with x:Load so rows without progress / labels never create those controls.</summary>
    public bool HasProgress => Task.PercentDone > 0 && !Task.Done;
    public bool HasLabels => Task.Labels.Count > 0;

    public string Identifier => Task.Identifier;
}

public sealed partial class TaskRowTemplateSelector : DataTemplateSelector
{
    public DataTemplate? TaskTemplate { get; set; }
    public DataTemplate? HeaderTemplate { get; set; }

    protected override DataTemplate SelectTemplateCore(object item) => item is HeaderRow ? HeaderTemplate! : TaskTemplate!;
    protected override DataTemplate SelectTemplateCore(object item, DependencyObject container) => SelectTemplateCore(item);
}

public static class CollectionSync
{
    /// <summary>Updates <paramref name="target"/> to match <paramref name="source"/> with minimal moves/inserts (keeps scroll position and selection).</summary>
    public static void Apply<T>(ObservableCollection<T> target, IReadOnlyList<T> source) where T : class
    {
        var wanted = new HashSet<T>(source, ReferenceEqualityComparer.Instance as IEqualityComparer<T>);
        for (var i = target.Count - 1; i >= 0; i--)
            if (!wanted.Contains(target[i])) target.RemoveAt(i);
        for (var i = 0; i < source.Count; i++)
        {
            if (i < target.Count && ReferenceEquals(target[i], source[i])) continue;
            var existing = -1;
            for (var j = i + 1; j < target.Count; j++)
                if (ReferenceEquals(target[j], source[i])) { existing = j; break; }
            if (existing >= 0) target.Move(existing, i);
            else target.Insert(i, source[i]);
        }
        while (target.Count > source.Count) target.RemoveAt(target.Count - 1);
    }
}
