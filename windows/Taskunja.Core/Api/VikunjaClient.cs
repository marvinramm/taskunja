using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Taskunja.Core.Api;

public sealed class ApiException(HttpStatusCode status, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
}

public sealed class OfflineException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Thin, allocation-friendly client for the Vikunja REST API (/api/v1). One shared
/// <see cref="HttpClient"/> with connection pooling and compression.
/// </summary>
public sealed class VikunjaClient
{
    private readonly HttpClient _http;
    private readonly Func<string?> _token;
    public string ApiUrl { get; }

    /// <summary>Used in the user agent and in the title of the API token Taskunja creates.</summary>
    public static string PlatformName => OperatingSystem.IsWindows() ? "Windows" : "Linux";

    private static readonly HttpMessageHandler SharedHandler = new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        ConnectTimeout = TimeSpan.FromSeconds(15),
    };

    public VikunjaClient(string apiUrl, Func<string?> token, HttpMessageHandler? handler = null)
    {
        ApiUrl = apiUrl;
        _token = token;
        _http = new HttpClient(handler ?? SharedHandler, disposeHandler: false)
        {
            BaseAddress = new Uri(apiUrl),
            Timeout = TimeSpan.FromSeconds(60),
        };
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"Taskunja-{PlatformName}/1.0");
    }

    /// <summary>"tasks.example.com" → "https://tasks.example.com/api/v1/"</summary>
    public static string NormalizeServerUrl(string input)
    {
        var url = input.Trim().TrimEnd('/');
        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            url = "https://" + url;
        if (url.EndsWith("/api/v1", StringComparison.OrdinalIgnoreCase)) url = url[..^7];
        return url.TrimEnd('/') + "/api/v1/";
    }

    public static string FrontendUrl(string apiUrl) => apiUrl.TrimEnd('/')[..^"/api/v1".Length];

    // ---- plumbing ------------------------------------------------------------------------

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, HttpContent? content, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(method, path) { Content = content };
        var token = _token();
        if (!string.IsNullOrEmpty(token)) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        HttpResponseMessage resp;
        try
        {
            resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException e) { throw new OfflineException(e.Message, e); }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested) { throw new OfflineException("Timeout", e); }
        if (!resp.IsSuccessStatusCode)
        {
            var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var message = $"HTTP {(int)resp.StatusCode}";
            try
            {
                var m = JsonSerializer.Deserialize(body, ApiJson.Default.MessageDto);
                if (!string.IsNullOrWhiteSpace(m?.Message)) message = m.Message;
            }
            catch (JsonException) { }
            var status = resp.StatusCode;
            resp.Dispose();
            throw new ApiException(status, message);
        }
        return resp;
    }

    private static StringContent Json<T>(T value, JsonTypeInfo<T> info) =>
        new(JsonSerializer.Serialize(value, info), Encoding.UTF8, "application/json");

    private static StringContent Json(JsonNode node) => new(node.ToJsonString(), Encoding.UTF8, "application/json");

    private async Task<T> ReadAsync<T>(HttpResponseMessage resp, JsonTypeInfo<T> info, CancellationToken ct)
    {
        using (resp)
        {
            await using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            return (await JsonSerializer.DeserializeAsync(s, info, ct).ConfigureAwait(false))!;
        }
    }

    private async Task<T> GetAsync<T>(string path, JsonTypeInfo<T> info, CancellationToken ct) =>
        await ReadAsync(await SendAsync(HttpMethod.Get, path, null, ct).ConfigureAwait(false), info, ct).ConfigureAwait(false);

    private async Task<JsonElement> GetElementAsync(string path, CancellationToken ct)
    {
        using var resp = await SendAsync(HttpMethod.Get, path, null, ct).ConfigureAwait(false);
        await using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(s, cancellationToken: ct).ConfigureAwait(false);
        return doc.RootElement.Clone();
    }

    private async Task<JsonElement> SendElementAsync(HttpMethod method, string path, JsonNode body, CancellationToken ct)
    {
        using var resp = await SendAsync(method, path, Json(body), ct).ConfigureAwait(false);
        await using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(s, cancellationToken: ct).ConfigureAwait(false);
        return doc.RootElement.Clone();
    }

    private static string Q(string s) => Uri.EscapeDataString(s);

    // ---- auth ----------------------------------------------------------------------------

    public Task<InfoDto> InfoAsync(CancellationToken ct = default) => GetAsync("info", ApiJson.Default.InfoDto, ct);

    public async Task<string> LoginAsync(string username, string password, string? totp, CancellationToken ct = default)
    {
        var body = new LoginRequest { Username = username, Password = password, TotpPasscode = string.IsNullOrWhiteSpace(totp) ? null : totp };
        var resp = await SendAsync(HttpMethod.Post, "login", Json(body, ApiJson.Default.LoginRequest), ct).ConfigureAwait(false);
        return (await ReadAsync(resp, ApiJson.Default.TokenResponse, ct).ConfigureAwait(false)).Token;
    }

    public Task<UserDto> UserAsync(CancellationToken ct = default) => GetAsync("user", ApiJson.Default.UserDto, ct);

    public Task<Dictionary<string, Dictionary<string, JsonElement>>> RoutesAsync(CancellationToken ct = default) =>
        GetAsync("routes", ApiJson.Default.DictionaryStringDictionaryStringJsonElement, ct);

    public async Task<ApiTokenDto> CreateTokenAsync(ApiTokenCreate body, CancellationToken ct = default) =>
        await ReadAsync(await SendAsync(HttpMethod.Put, "tokens", Json(body, ApiJson.Default.ApiTokenCreate), ct).ConfigureAwait(false), ApiJson.Default.ApiTokenDto, ct).ConfigureAwait(false);

    public async Task DeleteTokenAsync(long id, CancellationToken ct = default) =>
        (await SendAsync(HttpMethod.Delete, $"tokens/{id}", null, ct).ConfigureAwait(false)).Dispose();

    // ---- paged lists ---------------------------------------------------------------------

    private async Task<List<T>> PagedAsync<T>(Func<int, string> path, JsonTypeInfo<List<T>> info, CancellationToken ct, int maxPages = 100)
    {
        var all = new List<T>();
        for (var page = 1; page <= maxPages; page++)
        {
            var resp = await SendAsync(HttpMethod.Get, path(page), null, ct).ConfigureAwait(false);
            var totalPages = resp.Headers.TryGetValues("x-pagination-total-pages", out var v) && int.TryParse(v.FirstOrDefault(), out var tp) ? tp : 1;
            var items = await ReadAsync(resp, info, ct).ConfigureAwait(false);
            all.AddRange(items);
            if (page >= totalPages || items.Count == 0) break;
        }
        return all;
    }

    public Task<List<ProjectDto>> ProjectsAsync(CancellationToken ct = default) =>
        PagedAsync(p => $"projects?page={p}&per_page=100&is_archived=false", ApiJson.Default.ListProjectDto, ct);

    public Task<List<LabelDto>> LabelsAsync(CancellationToken ct = default) =>
        PagedAsync(p => $"labels?page={p}&per_page=100", ApiJson.Default.ListLabelDto, ct);

    private bool _legacyTasks;

    /// <summary>All tasks matching <paramref name="filter"/> (GET /tasks, falling back to /tasks/all on old servers).</summary>
    public async Task<List<JsonElement>> TasksAsync(string filter, CancellationToken ct = default)
    {
        async Task<List<JsonElement>> Load(string endpoint)
        {
            var all = new List<JsonElement>();
            for (var page = 1; page <= 100; page++)
            {
                using var resp = await SendAsync(HttpMethod.Get, $"{endpoint}?page={page}&per_page=250&sort_by=due_date&order_by=asc&filter={Q(filter)}", null, ct).ConfigureAwait(false);
                var totalPages = resp.Headers.TryGetValues("x-pagination-total-pages", out var v) && int.TryParse(v.FirstOrDefault(), out var tp) ? tp : 1;
                await using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                using var doc = await JsonDocument.ParseAsync(s, cancellationToken: ct).ConfigureAwait(false);
                var count = 0;
                foreach (var e in doc.RootElement.EnumerateArray()) { all.Add(e.Clone()); count++; }
                if (page >= totalPages || count == 0) break;
            }
            return all;
        }
        if (!_legacyTasks)
        {
            try { return await Load("tasks").ConfigureAwait(false); }
            catch (ApiException e) when (e.Status is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed) { _legacyTasks = true; }
        }
        return await Load("tasks/all").ConfigureAwait(false);
    }

    // ---- tasks ---------------------------------------------------------------------------

    public Task<JsonElement> TaskAsync(long id, CancellationToken ct = default) => GetElementAsync($"tasks/{id}", ct);

    public Task<JsonElement> CreateTaskAsync(long projectId, JsonObject body, CancellationToken ct = default) =>
        SendElementAsync(HttpMethod.Put, $"projects/{projectId}/tasks", body, ct);

    public Task<JsonElement> UpdateTaskAsync(long id, JsonObject body, CancellationToken ct = default) =>
        SendElementAsync(HttpMethod.Post, $"tasks/{id}", body, ct);

    public async Task DeleteTaskAsync(long id, CancellationToken ct = default) =>
        (await SendAsync(HttpMethod.Delete, $"tasks/{id}", null, ct).ConfigureAwait(false)).Dispose();

    public async Task SetTaskLabelsAsync(long id, IEnumerable<LabelRef> labels, CancellationToken ct = default)
    {
        var body = new LabelBulkRequest { Labels = labels.Select(Mapping.ToDto).ToList() };
        (await SendAsync(HttpMethod.Post, $"tasks/{id}/labels/bulk", Json(body, ApiJson.Default.LabelBulkRequest), ct).ConfigureAwait(false)).Dispose();
    }

    public async Task<LabelDto> CreateLabelAsync(string title, string hexColor = "", CancellationToken ct = default) =>
        await ReadAsync(await SendAsync(HttpMethod.Put, "labels", Json(new LabelDto { Title = title, HexColor = hexColor }, ApiJson.Default.LabelDto), ct).ConfigureAwait(false), ApiJson.Default.LabelDto, ct).ConfigureAwait(false);

    public async Task<ProjectDto> CreateProjectAsync(ProjectCreate body, CancellationToken ct = default) =>
        await ReadAsync(await SendAsync(HttpMethod.Put, "projects", Json(body, ApiJson.Default.ProjectCreate), ct).ConfigureAwait(false), ApiJson.Default.ProjectDto, ct).ConfigureAwait(false);

    /// <summary>
    /// Changes a project: loads the current server copy, applies <paramref name="change"/> and sends the whole
    /// object back, so fields Taskunja does not know (description, identifier, …) are kept.
    /// </summary>
    public async Task<ProjectDto> UpdateProjectAsync(long id, Action<JsonObject> change, CancellationToken ct = default)
    {
        var current = await GetElementAsync($"projects/{id}", ct).ConfigureAwait(false);
        var body = JsonObject.Create(current) ?? throw new ApiException(System.Net.HttpStatusCode.NotFound, $"Project {id} not found");
        change(body);
        return await ReadAsync(await SendAsync(HttpMethod.Post, $"projects/{id}", Json(body), ct).ConfigureAwait(false), ApiJson.Default.ProjectDto, ct).ConfigureAwait(false);
    }

    /// <summary>Deletes a project with all its tasks and child projects.</summary>
    public async Task DeleteProjectAsync(long id, CancellationToken ct = default) =>
        (await SendAsync(HttpMethod.Delete, $"projects/{id}", null, ct).ConfigureAwait(false)).Dispose();

    public Task<List<ProjectViewDto>> ProjectViewsAsync(long projectId, CancellationToken ct = default) =>
        GetAsync($"projects/{projectId}/views", ApiJson.Default.ListProjectViewDto, ct);

    /// <summary>Tasks of a project view. For kanban views the server returns buckets containing tasks.</summary>
    public Task<JsonElement> ViewTasksAsync(long projectId, long viewId, string? filter = null, int page = 1, CancellationToken ct = default) =>
        GetElementAsync($"projects/{projectId}/views/{viewId}/tasks?page={page}&per_page=100" + (filter is null ? "" : "&filter=" + Q(filter)), ct);

    public async Task MoveToBucketAsync(long projectId, long viewId, long bucketId, long taskId, CancellationToken ct = default)
    {
        var body = new TaskBucketRequest { TaskId = taskId, BucketId = bucketId, ProjectViewId = viewId };
        (await SendAsync(HttpMethod.Post, $"projects/{projectId}/views/{viewId}/buckets/{bucketId}/tasks", Json(body, ApiJson.Default.TaskBucketRequest), ct).ConfigureAwait(false)).Dispose();
    }

    public async Task<BucketDto> CreateBucketAsync(long projectId, long viewId, string title, CancellationToken ct = default) =>
        await ReadAsync(await SendAsync(HttpMethod.Put, $"projects/{projectId}/views/{viewId}/buckets", Json(new BucketCreate { Title = title }, ApiJson.Default.BucketCreate), ct).ConfigureAwait(false), ApiJson.Default.BucketDto, ct).ConfigureAwait(false);

    // ---- comments & attachments ----------------------------------------------------------

    public Task<List<CommentDto>> CommentsAsync(long taskId, CancellationToken ct = default) =>
        GetAsync($"tasks/{taskId}/comments", ApiJson.Default.ListCommentDto, ct);

    public async Task<CommentDto> AddCommentAsync(long taskId, string html, CancellationToken ct = default) =>
        await ReadAsync(await SendAsync(HttpMethod.Put, $"tasks/{taskId}/comments", Json(new CommentCreate { Comment = html }, ApiJson.Default.CommentCreate), ct).ConfigureAwait(false), ApiJson.Default.CommentDto, ct).ConfigureAwait(false);

    public async Task DeleteCommentAsync(long taskId, long commentId, CancellationToken ct = default) =>
        (await SendAsync(HttpMethod.Delete, $"tasks/{taskId}/comments/{commentId}", null, ct).ConfigureAwait(false)).Dispose();

    public Task<List<AttachmentDto>> AttachmentsAsync(long taskId, CancellationToken ct = default) =>
        GetAsync($"tasks/{taskId}/attachments", ApiJson.Default.ListAttachmentDto, ct);

    public async Task UploadAttachmentAsync(long taskId, string fileName, Stream data, string mime, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent();
        var file = new StreamContent(data);
        file.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(mime) ? "application/octet-stream" : mime);
        form.Add(file, "files", fileName);
        (await SendAsync(HttpMethod.Put, $"tasks/{taskId}/attachments", form, ct).ConfigureAwait(false)).Dispose();
    }

    public async Task DownloadAttachmentAsync(long taskId, long attachmentId, Stream target, CancellationToken ct = default)
    {
        using var resp = await SendAsync(HttpMethod.Get, $"tasks/{taskId}/attachments/{attachmentId}", null, ct).ConfigureAwait(false);
        await resp.Content.CopyToAsync(target, ct).ConfigureAwait(false);
    }

    public async Task DeleteAttachmentAsync(long taskId, long attachmentId, CancellationToken ct = default) =>
        (await SendAsync(HttpMethod.Delete, $"tasks/{taskId}/attachments/{attachmentId}", null, ct).ConfigureAwait(false)).Dispose();
}
