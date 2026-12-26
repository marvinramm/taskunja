namespace Taskunja.Core.Logic;

/// <summary>Three-way merge of a task, so changes made on two devices do not overwrite each other.</summary>
public static class TaskMerge
{
    /// <summary>
    /// Applies what changed from <paramref name="before"/> to <paramref name="after"/> on top of
    /// <paramref name="current"/>. If both changed the same field, <paramref name="after"/> wins.
    /// </summary>
    public static TaskItem Apply(TaskItem before, TaskItem after, TaskItem current)
    {
        T Pick<T>(Func<TaskItem, T> field) =>
            EqualityComparer<T>.Default.Equals(field(before), field(after)) ? field(current) : field(after);
        // The local database keeps milliseconds only.
        DateTimeOffset? PickDate(Func<TaskItem, DateTimeOffset?> field) =>
            field(before)?.ToUnixTimeMilliseconds() == field(after)?.ToUnixTimeMilliseconds() ? field(current) : field(after);

        return current with
        {
            ProjectId = Pick(t => t.ProjectId),
            Title = Pick(t => t.Title),
            Description = Pick(t => t.Description),
            Done = Pick(t => t.Done),
            DoneAt = before.Done == after.Done ? current.DoneAt : after.DoneAt,
            DueDate = PickDate(t => t.DueDate),
            StartDate = PickDate(t => t.StartDate),
            EndDate = PickDate(t => t.EndDate),
            Priority = Pick(t => t.Priority),
            PercentDone = Pick(t => t.PercentDone),
            HexColor = Pick(t => t.HexColor),
            IsFavorite = Pick(t => t.IsFavorite),
            RepeatAfter = Pick(t => t.RepeatAfter),
            RepeatMode = Pick(t => t.RepeatMode),
            BucketId = Pick(t => t.BucketId),
            Reminders = before.Reminders.Select(Key).SequenceEqual(after.Reminders.Select(Key)) ? current.Reminders : after.Reminders,
            Labels = Labels(before.Labels, after.Labels, current.Labels),
        };
    }

    // Reminders are stored in seconds.
    private static (long?, long, string) Key(Reminder r) => (r.Absolute?.ToUnixTimeSeconds(), r.RelativePeriod, r.RelativeTo ?? "");

    /// <summary>Labels typed in Quick Add have the id 0 until they exist on the server.</summary>
    private static bool Same(LabelRef a, LabelRef b) =>
        a.Id > 0 && b.Id > 0 ? a.Id == b.Id : a.Title.Equals(b.Title, StringComparison.CurrentCultureIgnoreCase);

    private static IReadOnlyList<LabelRef> Labels(IReadOnlyList<LabelRef> before, IReadOnlyList<LabelRef> after, IReadOnlyList<LabelRef> current)
    {
        var removed = before.Where(b => !after.Any(a => Same(a, b))).ToList();
        var added = after.Where(a => !before.Any(b => Same(a, b)) && !current.Any(c => Same(a, c)));
        return [.. current.Where(c => !removed.Any(r => Same(r, c))), .. added];
    }
}
