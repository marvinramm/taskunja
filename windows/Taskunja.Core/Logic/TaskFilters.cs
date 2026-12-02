namespace Taskunja.Core.Logic;

public enum ListMode { Today, Upcoming, All, Favorites, NoDate, Project, Label }

public enum ListSort { Due, Priority, Title }

public sealed record ListOptions(
    ListMode Mode = ListMode.Today,
    long ProjectId = 0,
    long LabelId = 0,
    bool IncludeNoDate = false,
    ListSort Sort = ListSort.Due,
    int MinPriority = 0);

/// <summary>Shared list definitions (identical semantics to the Android app).</summary>
public static class TaskFilters
{
    public static readonly IComparer<TaskItem> DefaultOrder = Comparer<TaskItem>.Create((a, b) =>
    {
        var c = (a.DueDate is null).CompareTo(b.DueDate is null);
        if (c != 0) return c;
        c = Nullable.Compare(a.DueDate, b.DueDate);
        if (c != 0) return c;
        c = b.Priority.CompareTo(a.Priority);
        if (c != 0) return c;
        c = a.Position.CompareTo(b.Position);
        return c != 0 ? c : a.Id.CompareTo(b.Id);
    });

    public static readonly IComparer<TaskItem> PriorityOrder = Comparer<TaskItem>.Create((a, b) =>
    {
        var c = b.Priority.CompareTo(a.Priority);
        return c != 0 ? c : DefaultOrder.Compare(a, b);
    });

    public static readonly IComparer<TaskItem> TitleOrder = Comparer<TaskItem>.Create((a, b) =>
    {
        var c = string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase);
        return c != 0 ? c : DefaultOrder.Compare(a, b);
    });

    /// <summary>Local midnight of <paramref name="day"/> (with the UTC offset valid on that day).</summary>
    public static DateTimeOffset StartOfDay(DateOnly? day = null) =>
        new((day ?? DateOnly.FromDateTime(DateTime.Now)).ToDateTime(TimeOnly.MinValue, DateTimeKind.Local));

    public static DateTimeOffset EndOfDay(DateOnly? day = null) => StartOfDay((day ?? DateOnly.FromDateTime(DateTime.Now)).AddDays(1)).AddTicks(-1);

    public static IEnumerable<TaskItem> Open(IEnumerable<TaskItem> tasks) => tasks.Where(t => !t.Done && !t.PendingDelete);

    public static List<TaskItem> Overdue(IEnumerable<TaskItem> tasks)
    {
        var start = StartOfDay();
        return Sorted(Open(tasks).Where(t => t.DueDate < start), DefaultOrder);
    }

    public static List<TaskItem> DueToday(IEnumerable<TaskItem> tasks)
    {
        var start = StartOfDay();
        var end = EndOfDay();
        return Sorted(Open(tasks).Where(t => t.DueDate >= start && t.DueDate <= end), DefaultOrder);
    }

    public static List<TaskItem> Apply(ListOptions o, IEnumerable<TaskItem> tasks)
    {
        var open = Open(tasks).Where(t => t.Priority >= o.MinPriority);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var list = o.Mode switch
        {
            ListMode.Today => open.Where(t => t.DueDate <= EndOfDay(today) || (o.IncludeNoDate && t.DueDate is null)),
            ListMode.Upcoming => open.Where(t => t.DueDate <= EndOfDay(today.AddDays(7)) || (o.IncludeNoDate && t.DueDate is null)),
            ListMode.All => open,
            ListMode.Favorites => open.Where(t => t.IsFavorite),
            ListMode.NoDate => open.Where(t => t.DueDate is null),
            ListMode.Project => open.Where(t => t.ProjectId == o.ProjectId),
            ListMode.Label => open.Where(t => t.Labels.Any(l => l.Id == o.LabelId)),
            _ => open,
        };
        if (!o.IncludeNoDate && o.Mode is ListMode.Project or ListMode.Label or ListMode.Favorites or ListMode.All)
            list = list.Where(t => t.DueDate is not null);
        return Sorted(list, o.Sort switch
        {
            ListSort.Priority => PriorityOrder,
            ListSort.Title => TitleOrder,
            _ => DefaultOrder,
        });
    }

    /// <summary>Open tasks grouped by day for the next <paramref name="days"/> days.</summary>
    public static List<(DateOnly Day, List<TaskItem> Tasks)> ByDay(IEnumerable<TaskItem> tasks, int days = 14)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var groups = Open(tasks).Where(t => t.DueDate is not null)
            .GroupBy(t => DateOnly.FromDateTime(t.DueDate!.Value.LocalDateTime))
            .ToDictionary(g => g.Key, g => Sorted(g, DefaultOrder));
        return Enumerable.Range(0, days).Select(i => today.AddDays(i))
            .Select(d => (d, groups.TryGetValue(d, out var l) ? l : [])).ToList();
    }

    public static List<TaskItem> Later(IEnumerable<TaskItem> tasks, int days = 14)
    {
        var end = EndOfDay(DateOnly.FromDateTime(DateTime.Now).AddDays(days - 1));
        return Sorted(Open(tasks).Where(t => t.DueDate > end), DefaultOrder);
    }

    public static List<TaskItem> Search(IEnumerable<TaskItem> tasks, string query)
    {
        var q = query.Trim();
        if (q.Length == 0) return [];
        return Sorted(tasks.Where(t => !t.PendingDelete && (
            t.Title.Contains(q, StringComparison.CurrentCultureIgnoreCase) ||
            t.Description.Contains(q, StringComparison.CurrentCultureIgnoreCase) ||
            t.Identifier.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            t.Labels.Any(l => l.Title.Contains(q, StringComparison.CurrentCultureIgnoreCase)))), DefaultOrder);
    }

    private static List<TaskItem> Sorted(IEnumerable<TaskItem> items, IComparer<TaskItem> order)
    {
        var list = items.ToList();
        list.Sort(order);
        return list;
    }
}
