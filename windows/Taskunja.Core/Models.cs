namespace Taskunja.Core;

public sealed record LabelRef(long Id, string Title, string HexColor = "");

/// <summary>
/// A reminder is either absolute (<see cref="Absolute"/>) or relative to one of the task dates
/// (<see cref="RelativeTo"/> = "due_date" | "start_date" | "end_date", <see cref="RelativePeriod"/> in seconds, negative = before).
/// </summary>
public sealed record Reminder(DateTimeOffset? Absolute = null, long RelativePeriod = 0, string? RelativeTo = null)
{
    public DateTimeOffset? Resolve(TaskItem task)
    {
        if (string.IsNullOrEmpty(RelativeTo)) return Absolute;
        var baseDate = RelativeTo switch
        {
            "start_date" => task.StartDate,
            "end_date" => task.EndDate,
            _ => task.DueDate,
        };
        return baseDate?.AddSeconds(RelativePeriod);
    }
}

/// <summary>A task as stored locally. Immutable – use <c>with</c> to change it.</summary>
public sealed record TaskItem
{
    /// <summary>Server id, or a negative temporary id for tasks created offline.</summary>
    public long Id { get; init; }
    public long ProjectId { get; init; }
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public bool Done { get; init; }
    public DateTimeOffset? DoneAt { get; init; }
    public DateTimeOffset? DueDate { get; init; }
    public DateTimeOffset? StartDate { get; init; }
    public DateTimeOffset? EndDate { get; init; }
    public int Priority { get; init; }
    public double PercentDone { get; init; }
    public string HexColor { get; init; } = "";
    public bool IsFavorite { get; init; }
    public long RepeatAfter { get; init; }
    /// <summary>0 = repeat_after, 1 = monthly, 2 = from completion date.</summary>
    public int RepeatMode { get; init; }
    public long BucketId { get; init; }
    public double Position { get; init; }
    public string Identifier { get; init; } = "";
    public long Index { get; init; }
    public IReadOnlyList<LabelRef> Labels { get; init; } = [];
    public IReadOnlyList<Reminder> Reminders { get; init; } = [];
    public int CommentCount { get; init; }
    public int AttachmentCount { get; init; }
    public DateTimeOffset? Created { get; init; }
    public DateTimeOffset? Updated { get; init; }
    /// <summary>Last JSON received from the server; base for updates so unknown fields are never lost.</summary>
    public string? Raw { get; init; }
    public bool Dirty { get; init; }
    public bool LabelsDirty { get; init; }
    public bool PendingDelete { get; init; }
    public long SyncStamp { get; init; }

    public bool IsLocalOnly => Id < 0;
    public bool IsRepeating => RepeatAfter > 0 || RepeatMode == 1;
    public bool HasPendingChanges => Dirty || LabelsDirty || PendingDelete || IsLocalOnly;

    // Records compare collections by reference; compare content so "did it change while syncing?" works.
    public bool Equals(TaskItem? other) =>
        other is not null && Id == other.Id && ProjectId == other.ProjectId && Title == other.Title &&
        Description == other.Description && Done == other.Done && DoneAt == other.DoneAt && DueDate == other.DueDate &&
        StartDate == other.StartDate && EndDate == other.EndDate && Priority == other.Priority &&
        PercentDone.Equals(other.PercentDone) && HexColor == other.HexColor && IsFavorite == other.IsFavorite &&
        RepeatAfter == other.RepeatAfter && RepeatMode == other.RepeatMode && BucketId == other.BucketId &&
        Labels.SequenceEqual(other.Labels) && Reminders.SequenceEqual(other.Reminders) &&
        Dirty == other.Dirty && LabelsDirty == other.LabelsDirty && PendingDelete == other.PendingDelete;

    public override int GetHashCode() => HashCode.Combine(Id, Title, DueDate, Done);
}

public sealed record Project
{
    public long Id { get; init; }
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Identifier { get; init; } = "";
    public string HexColor { get; init; } = "";
    public long ParentId { get; init; }
    public bool IsArchived { get; init; }
    public bool IsFavorite { get; init; }
    public double Position { get; init; }
    public long ListViewId { get; init; }
    public long KanbanViewId { get; init; }
    public long DoneBucketId { get; init; }

    /// <summary>Vikunja exposes saved filters as pseudo projects with ids below -1.</summary>
    public bool IsSavedFilter => Id < -1;
}

public sealed record Label(long Id, string Title, string HexColor = "", string Description = "");

public sealed record Session(string ApiUrl, string Token, long TokenId, string Username, string DisplayName);

public sealed record Comment(long Id, string Text, string Author, string AuthorUsername, DateTimeOffset? Created);

public sealed record Attachment(long Id, long TaskId, string Name, string Mime, long Size, DateTimeOffset? Created);

public sealed record Bucket(long Id, string Title, int Limit, double Position, IReadOnlyList<TaskItem> Tasks);
