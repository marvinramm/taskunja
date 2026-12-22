using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using Taskunja.Core;

namespace Taskunja.App.ViewModels;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }

    protected void RaiseAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

public static class Palette
{
    private static readonly Dictionary<Color, IBrush> Cache = [];

    /// <summary>Theme the window actually uses (set by MainWindow). Brushes created in code must follow it.</summary>
    public static bool Dark { get; set; }

    public static Color? Parse(string? hex)
    {
        var h = hex?.TrimStart('#');
        return h is { Length: 6 } && uint.TryParse(h, System.Globalization.NumberStyles.HexNumber, null, out var rgb) ? Color.FromUInt32(0xFF000000 | rgb) : null;
    }

    public static IBrush Brush(Color c)
    {
        if (!Cache.TryGetValue(c, out var b)) Cache[c] = b = new SolidColorBrush(c).ToImmutable();
        return b;
    }

    public static IBrush? Brush(string? hex) => Parse(hex) is { } c ? Brush(c) : null;

    public static Color Overdue => Dark ? Color.FromRgb(0xFF, 0x7B, 0x78) : Color.FromRgb(0xD3, 0x2F, 0x2F);
    public static readonly Color NeutralLabel = Color.FromRgb(0x80, 0x80, 0x90);

    public static Color? Priority(int p) => p switch
    {
        >= 4 => Color.FromRgb(0xE5, 0x39, 0x35),
        3 => Color.FromRgb(0xFB, 0x8C, 0x00),
        2 => Color.FromRgb(0xF9, 0xA8, 0x25),
        1 => Color.FromRgb(0x43, 0xA0, 0x47),
        _ => null,
    };

    public static readonly string[] Swatches = ["e53935", "fb8c00", "fdd835", "43a047", "00897b", "039be5", "4f46e5", "8e24aa", "d81b60", "6d4c41", "546e7a"];

    public static IBrush Secondary => Brush(Dark ? Color.FromRgb(0xB5, 0xB2, 0xC4) : Color.FromRgb(0x60, 0x5D, 0x70));
    public static IBrush Outline => Brush(Dark ? Color.FromArgb(0x8B, 255, 255, 255) : Color.FromArgb(0x72, 0, 0, 0));
    public static IBrush Accent => Brush(Dark ? Color.FromRgb(0xA5, 0xA0, 0xFF) : Color.FromRgb(0x4F, 0x46, 0xE5));

    /// <summary>User colors as text: lighter on dark, darker on light backgrounds.</summary>
    public static Color Readable(Color c)
    {
        var (target, amount) = Dark ? (255.0, 0.45) : (0.0, 0.25);
        byte Mix(byte v) => (byte)Math.Round(v + (target - v) * amount);
        return Color.FromRgb(Mix(c.R), Mix(c.G), Mix(c.B));
    }
}

public abstract class RowBase : Observable
{
    public abstract string Key { get; }
}

public sealed class HeaderRow(string key, string text, IBrush? brush = null) : RowBase
{
    public override string Key { get; } = "h:" + key;
    public string Text { get; } = text;
    public IBrush Brush { get; } = brush ?? Palette.Accent;
}

/// <summary>A task in a list. Instances are reused across refreshes (keyed by id) so updates are cheap.</summary>
public sealed class TaskRow : RowBase
{
    public TaskItem Task { get; private set; } = null!;
    public Project? Project { get; private set; }
    public bool ShowProject { get; private set; }

    public override string Key => "t:" + Task.Id;
    public long Id => Task.Id;

    public TaskRow(TaskItem task, Project? project, bool showProject) => Update(task, project, showProject, force: true);

    public void Update(TaskItem task, Project? project, bool showProject, bool force = false)
    {
        if (!force && task.Equals(Task) && Equals(project, Project) && showProject == ShowProject
            && task.CommentCount == Task.CommentCount && task.AttachmentCount == Task.AttachmentCount)
        {
            Task = task;
            return;
        }
        Task = task;
        Project = project;
        ShowProject = showProject;
        RaiseAll();
    }
}

public static class CollectionSync
{
    /// <summary>Updates <paramref name="target"/> to match <paramref name="source"/> with minimal moves/inserts (keeps scroll position and selection).</summary>
    public static void Apply<T>(ObservableCollection<T> target, IReadOnlyList<T> source) where T : class
    {
        var wanted = new HashSet<T>(source, ReferenceEqualityComparer.Instance);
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
