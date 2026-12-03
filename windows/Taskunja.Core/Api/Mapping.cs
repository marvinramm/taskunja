using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Taskunja.Core.Api;

public static class Dates
{
    /// <summary>Vikunja uses the Go zero time to express "no date".</summary>
    public static DateTimeOffset? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.StartsWith("0001-01-01", StringComparison.Ordinal)) return null;
        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d)
            ? d.ToLocalTime()
            : null;
    }

    public static string Format(DateTimeOffset value) => value.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

    public static JsonNode? ToJson(DateTimeOffset? value) => value is null ? null : JsonValue.Create(Format(value.Value));
}

public static class Mapping
{
    public static TaskItem ToTask(JsonElement json, long stamp = 0)
    {
        var dto = json.Deserialize(ApiJson.Default.TaskDto)!;
        return new TaskItem
        {
            Id = dto.Id,
            ProjectId = dto.ProjectId,
            Title = dto.Title,
            Description = dto.Description,
            Done = dto.Done,
            DoneAt = Dates.Parse(dto.DoneAt),
            DueDate = Dates.Parse(dto.DueDate),
            StartDate = Dates.Parse(dto.StartDate),
            EndDate = Dates.Parse(dto.EndDate),
            Priority = dto.Priority,
            PercentDone = dto.PercentDone,
            HexColor = dto.HexColor.TrimStart('#'),
            IsFavorite = dto.IsFavorite,
            RepeatAfter = dto.RepeatAfter,
            RepeatMode = dto.RepeatMode,
            BucketId = dto.BucketId,
            Position = dto.Position,
            Identifier = dto.Identifier,
            Index = dto.Index,
            Labels = dto.Labels?.Select(l => new LabelRef(l.Id, l.Title, l.HexColor.TrimStart('#'))).ToList() ?? [],
            Reminders = dto.Reminders?.Select(r => string.IsNullOrEmpty(r.RelativeTo)
                ? new Reminder(Absolute: Dates.Parse(r.Reminder))
                : new Reminder(RelativePeriod: r.RelativePeriod, RelativeTo: r.RelativeTo)).ToList() ?? [],
            CommentCount = dto.CommentCount ?? 0,
            AttachmentCount = dto.Attachments?.Count ?? 0,
            Created = Dates.Parse(dto.Created),
            Updated = Dates.Parse(dto.Updated),
            Raw = json.GetRawText(),
            SyncStamp = stamp,
        };
    }

    public static JsonObject? BaseJson(TaskItem t)
    {
        if (t.Raw is null) return null;
        try { return JsonNode.Parse(t.Raw) as JsonObject; } catch (JsonException) { return null; }
    }

    /// <summary>
    /// Request body for create/update. Fields Taskunja does not edit are taken over from the last
    /// server state so they are never reset.
    /// </summary>
    public static JsonObject ToJson(TaskItem t, JsonObject? baseJson)
    {
        var o = baseJson is null ? new JsonObject() : (JsonObject)baseJson.DeepClone();
        long? baseProject = o["project_id"] is JsonValue pv && pv.TryGetValue<long>(out var p) ? p : null;
        if (t.Id > 0) o["id"] = t.Id;
        o["title"] = t.Title;
        o["description"] = t.Description;
        o["done"] = t.Done;
        o["due_date"] = Dates.ToJson(t.DueDate);
        o["start_date"] = Dates.ToJson(t.StartDate);
        o["end_date"] = Dates.ToJson(t.EndDate);
        o["priority"] = t.Priority;
        o["percent_done"] = t.PercentDone;
        o["hex_color"] = t.HexColor;
        o["is_favorite"] = t.IsFavorite;
        o["repeat_after"] = t.RepeatAfter;
        o["repeat_mode"] = t.RepeatMode;
        o["project_id"] = t.ProjectId;
        if (baseProject is not null && baseProject != t.ProjectId) o["bucket_id"] = 0;
        else if (t.BucketId > 0) o["bucket_id"] = t.BucketId;
        var reminders = new JsonArray();
        foreach (var r in t.Reminders)
        {
            var ro = new JsonObject();
            if (string.IsNullOrEmpty(r.RelativeTo)) ro["reminder"] = Dates.ToJson(r.Absolute);
            else
            {
                ro["relative_period"] = r.RelativePeriod;
                ro["relative_to"] = r.RelativeTo;
            }
            reminders.Add((JsonNode)ro);
        }
        o["reminders"] = reminders;
        // New task: labels are attached in a separate call after creation.
        if (baseJson is null) o["labels"] = new JsonArray();
        return o;
    }

    public static Project ToProject(ProjectDto p) => new()
    {
        Id = p.Id,
        Title = p.Title,
        Description = p.Description,
        Identifier = p.Identifier,
        HexColor = p.HexColor.TrimStart('#'),
        ParentId = p.ParentProjectId,
        IsArchived = p.IsArchived,
        IsFavorite = p.IsFavorite,
        Position = p.Position,
        ListViewId = p.Views?.FirstOrDefault(v => v.Kind == "list")?.Id ?? 0,
        KanbanViewId = p.Views?.FirstOrDefault(v => v.Kind == "kanban")?.Id ?? 0,
        DoneBucketId = p.Views?.FirstOrDefault(v => v.Kind == "kanban")?.DoneBucketId ?? 0,
    };

    public static ProjectUpdate ToUpdate(Project p) => new()
    {
        Id = p.Id,
        Title = p.Title,
        Description = p.Description,
        Identifier = p.Identifier,
        HexColor = p.HexColor.TrimStart('#'),
        ParentProjectId = p.ParentId,
        IsArchived = p.IsArchived,
        IsFavorite = p.IsFavorite,
        Position = p.Position,
    };

    public static Label ToLabel(LabelDto l) => new(l.Id, l.Title, l.HexColor.TrimStart('#'), l.Description);

    public static LabelDto ToDto(LabelRef l) => new() { Id = l.Id, Title = l.Title, HexColor = l.HexColor };
}
