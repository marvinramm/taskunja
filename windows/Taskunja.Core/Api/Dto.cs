using System.Text.Json;
using System.Text.Json.Serialization;

namespace Taskunja.Core.Api;

// Wire format of the Vikunja REST API (snake_case). Only what Taskunja uses is mapped;
// unknown fields are preserved through the raw JSON kept with every task.

public sealed class InfoDto
{
    public string Version { get; set; } = "";
    public string FrontendUrl { get; set; } = "";
    public string Motd { get; set; } = "";
    public bool TotpEnabled { get; set; }
    public AuthInfoDto? Auth { get; set; }
}

public sealed class AuthInfoDto
{
    [JsonPropertyName("openid_connect")] public OpenIdDto? OpenId { get; set; }
}

public sealed class OpenIdDto
{
    public bool Enabled { get; set; }
    public List<OpenIdProviderDto>? Providers { get; set; }
}

public sealed class OpenIdProviderDto
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class LoginRequest
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public bool LongToken { get; set; } = true;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? TotpPasscode { get; set; }
}

public sealed class TokenResponse
{
    public string Token { get; set; } = "";
}

public sealed class UserDto
{
    public long Id { get; set; }
    public string Username { get; set; } = "";
    public string Name { get; set; } = "";
    public UserSettingsDto? Settings { get; set; }
    [JsonIgnore] public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Username : Name;
}

public sealed class UserSettingsDto
{
    public long DefaultProjectId { get; set; }
}

public sealed class ProjectDto
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Identifier { get; set; } = "";
    public string HexColor { get; set; } = "";
    public long ParentProjectId { get; set; }
    public bool IsArchived { get; set; }
    public bool IsFavorite { get; set; }
    public double Position { get; set; }
    public List<ProjectViewDto>? Views { get; set; }
}

public sealed class ProjectViewDto
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    /// <summary>String ("list", "kanban", …) on current servers, int on some older builds.</summary>
    public JsonElement ViewKind { get; set; }
    public long DoneBucketId { get; set; }

    [JsonIgnore]
    public string Kind => ViewKind.ValueKind switch
    {
        JsonValueKind.String => ViewKind.GetString() ?? "list",
        JsonValueKind.Number => ViewKind.GetInt32() switch { 1 => "gantt", 2 => "table", 3 => "kanban", _ => "list" },
        _ => "list",
    };
}

public sealed class ProjectCreate
{
    public string Title { get; set; } = "";
    public string HexColor { get; set; } = "";
    public long ParentProjectId { get; set; }
}

/// <summary>Full project body for POST /projects/{id} (Vikunja overwrites every field it receives).</summary>
public sealed class ProjectUpdate
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Identifier { get; set; } = "";
    public string HexColor { get; set; } = "";
    public long ParentProjectId { get; set; }
    public bool IsArchived { get; set; }
    public bool IsFavorite { get; set; }
    public double Position { get; set; }
}

public sealed class LabelDto
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string HexColor { get; set; } = "";
}

public sealed class ReminderDto
{
    public string? Reminder { get; set; }
    public long RelativePeriod { get; set; }
    public string RelativeTo { get; set; } = "";
}

public sealed class TaskDto
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Done { get; set; }
    public string? DoneAt { get; set; }
    public string? DueDate { get; set; }
    public string? StartDate { get; set; }
    public string? EndDate { get; set; }
    public int Priority { get; set; }
    public double PercentDone { get; set; }
    public string HexColor { get; set; } = "";
    public bool IsFavorite { get; set; }
    public long RepeatAfter { get; set; }
    public int RepeatMode { get; set; }
    public long ProjectId { get; set; }
    public long BucketId { get; set; }
    public double Position { get; set; }
    public string Identifier { get; set; } = "";
    public long Index { get; set; }
    public List<LabelDto>? Labels { get; set; }
    public List<ReminderDto>? Reminders { get; set; }
    public List<JsonElement>? Attachments { get; set; }
    public int? CommentCount { get; set; }
    public string? Created { get; set; }
    public string? Updated { get; set; }
}

public sealed class BucketDto
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public int Limit { get; set; }
    public double Position { get; set; }
    public List<JsonElement>? Tasks { get; set; }
}

public sealed class BucketCreate
{
    public string Title { get; set; } = "";
}

public sealed class TaskBucketRequest
{
    public long TaskId { get; set; }
    public long BucketId { get; set; }
    public long ProjectViewId { get; set; }
}

public sealed class LabelBulkRequest
{
    public List<LabelDto> Labels { get; set; } = [];
}

public sealed class CommentDto
{
    public long Id { get; set; }
    public string Comment { get; set; } = "";
    public UserDto? Author { get; set; }
    public string? Created { get; set; }
}

public sealed class CommentCreate
{
    public string Comment { get; set; } = "";
}

public sealed class FileDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Mime { get; set; } = "";
    public long Size { get; set; }
}

public sealed class AttachmentDto
{
    public long Id { get; set; }
    public long TaskId { get; set; }
    public FileDto File { get; set; } = new();
    public string? Created { get; set; }
}

public sealed class ApiTokenCreate
{
    public string Title { get; set; } = "";
    public Dictionary<string, List<string>> Permissions { get; set; } = [];
    public string ExpiresAt { get; set; } = "";
}

public sealed class ApiTokenDto
{
    public long Id { get; set; }
    public string Token { get; set; } = "";
}

public sealed class MessageDto
{
    public string Message { get; set; } = "";
}

/// <summary>Source generated (reflection free) serializer – required for trimming and Native AOT.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    NumberHandling = JsonNumberHandling.AllowReadingFromString,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(InfoDto))]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(TokenResponse))]
[JsonSerializable(typeof(UserDto))]
[JsonSerializable(typeof(List<ProjectDto>))]
[JsonSerializable(typeof(ProjectDto))]
[JsonSerializable(typeof(List<ProjectViewDto>))]
[JsonSerializable(typeof(ProjectCreate))]
[JsonSerializable(typeof(ProjectUpdate))]
[JsonSerializable(typeof(List<LabelDto>))]
[JsonSerializable(typeof(LabelDto))]
[JsonSerializable(typeof(TaskDto))]
[JsonSerializable(typeof(List<BucketDto>))]
[JsonSerializable(typeof(BucketDto))]
[JsonSerializable(typeof(BucketCreate))]
[JsonSerializable(typeof(TaskBucketRequest))]
[JsonSerializable(typeof(LabelBulkRequest))]
[JsonSerializable(typeof(List<CommentDto>))]
[JsonSerializable(typeof(CommentDto))]
[JsonSerializable(typeof(CommentCreate))]
[JsonSerializable(typeof(List<AttachmentDto>))]
[JsonSerializable(typeof(ApiTokenCreate))]
[JsonSerializable(typeof(ApiTokenDto))]
[JsonSerializable(typeof(MessageDto))]
[JsonSerializable(typeof(Dictionary<string, Dictionary<string, JsonElement>>))]
[JsonSerializable(typeof(List<LabelRef>))]
[JsonSerializable(typeof(List<StoredReminder>))]
public sealed partial class ApiJson : JsonSerializerContext;

/// <summary>Reminder as stored in the local database.</summary>
public sealed class StoredReminder
{
    public string? Absolute { get; set; }
    public long RelativePeriod { get; set; }
    public string? RelativeTo { get; set; }
}
