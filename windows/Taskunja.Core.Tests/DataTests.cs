using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Taskunja.Core.Api;
using Taskunja.Core.Data;
using Taskunja.Core.Logic;

namespace Taskunja.Core.Tests;

public class TaskFiltersTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Now);
    private static DateTimeOffset At(int days) => new(Today.AddDays(days).ToDateTime(new TimeOnly(12, 0), DateTimeKind.Local));

    private static readonly List<TaskItem> Tasks =
    [
        new() { Id = 1, ProjectId = 1, Title = "Today", DueDate = At(0), Priority = 1 },
        new() { Id = 2, ProjectId = 1, Title = "Overdue", DueDate = At(-2) },
        new() { Id = 3, ProjectId = 2, Title = "No date", Priority = 4, Labels = [new LabelRef(7, "work")] },
        new() { Id = 4, ProjectId = 2, Title = "In five days", DueDate = At(5), Labels = [new LabelRef(7, "work")] },
        new() { Id = 5, ProjectId = 2, Title = "Done", DueDate = At(0), Done = true },
        new() { Id = 6, ProjectId = 1, Title = "Next month", DueDate = At(30), IsFavorite = true },
    ];

    private static long[] Ids(ListOptions o) => TaskFilters.Apply(o, Tasks).Select(t => t.Id).ToArray();

    [Fact] public void TodayWithoutUndated() => Assert.Equal([2L, 1L], Ids(new(ListMode.Today)));
    [Fact] public void TodayWithUndated() => Assert.Equal([2L, 1L, 3L], Ids(new(ListMode.Today, IncludeNoDate: true)));
    [Fact] public void Upcoming() => Assert.Equal([2L, 1L, 4L], Ids(new(ListMode.Upcoming)));
    [Fact] public void LabelList() => Assert.Equal([4L, 3L], Ids(new(ListMode.Label, LabelId: 7, IncludeNoDate: true)));
    [Fact] public void PriorityFilter() => Assert.Equal([3L], Ids(new(ListMode.All, MinPriority: 3, IncludeNoDate: true)));
    [Fact] public void TitleSort() => Assert.Equal([4L, 6L, 3L, 2L, 1L], Ids(new(ListMode.All, Sort: ListSort.Title, IncludeNoDate: true)));
    [Fact] public void Search() => Assert.Equal([4L, 3L], TaskFilters.Search(Tasks, "work").Select(t => t.Id).ToArray());
}

public class HtmlTests
{
    [Fact] public void RoundTrip()
    {
        var html = HtmlText.FromPlain("Line 1\nLine <2>\n\nPara");
        Assert.Equal("<p>Line 1<br>Line &lt;2&gt;</p><p>Para</p>", html);
        Assert.Equal("Line 1\nLine <2>\n\nPara", HtmlText.ToPlain(html).Replace("\n\n\n", "\n\n"));
    }
}

/// <summary>In-memory fake of the parts of the Vikunja API the sync engine uses.</summary>
internal sealed class FakeVikunja : HttpMessageHandler
{
    public readonly Dictionary<long, JsonObject> Tasks = [];
    public readonly List<string> Calls = [];
    /// <summary>Requests the server refuses, e.g. "PUT projects/9/tasks".</summary>
    public readonly Dictionary<string, HttpStatusCode> Refuse = [];
    /// <summary>Runs before a request is answered, to change something while it is on its way.</summary>
    public Action<string>? OnCall;
    private long _nextId = 100;

    public FakeVikunja AddTask(long id, string title, long project = 1, bool done = false)
    {
        Tasks[id] = new JsonObject { ["id"] = id, ["title"] = title, ["project_id"] = project, ["done"] = done, ["due_date"] = "0001-01-01T00:00:00Z", ["custom_field"] = "keep me" };
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath.Replace("/api/v1/", "");
        Calls.Add($"{request.Method} {path}");
        OnCall?.Invoke($"{request.Method} {path}");
        if (Refuse.TryGetValue($"{request.Method} {path}", out var status))
            return new HttpResponseMessage(status) { Content = new StringContent("""{"message":"refused"}""") };
        var body = request.Content is null ? null : JsonNode.Parse(await request.Content.ReadAsStringAsync(ct)) as JsonObject;
        string json;
        switch (request.Method.Method, path)
        {
            case ("GET", "projects"): json = """[{"id":1,"title":"Inbox"},{"id":-1,"title":"Favorites"}]"""; break;
            case ("GET", "labels"): json = """[{"id":7,"title":"work"}]"""; break;
            case ("GET", "user"): json = """{"id":1,"username":"alex","settings":{"default_project_id":1}}"""; break;
            case ("GET", "tasks"):
                json = new JsonArray(Tasks.Values.Where(t => !(bool)t["done"]!).Select(t => (JsonNode)t.DeepClone()).ToArray()).ToJsonString();
                break;
            case ("GET", var p) when p.StartsWith("tasks/") && Tasks.TryGetValue(long.Parse(p["tasks/".Length..]), out var one): json = one.ToJsonString(); break;
            case ("PUT", "projects/1/tasks"):
                var id = _nextId++;
                body!["id"] = id;
                Tasks[id] = body;
                json = body.ToJsonString();
                break;
            case ("POST", var p) when p.StartsWith("tasks/") && p.EndsWith("/labels/bulk"):
                Tasks[long.Parse(p.Split('/')[1])]["labels"] = body!["labels"]!.DeepClone();
                json = "{}";
                break;
            case ("POST", var p) when p.StartsWith("tasks/") && Tasks.ContainsKey(long.Parse(p["tasks/".Length..])):
                var tid = long.Parse(p["tasks/".Length..]);
                Tasks[tid] = body!;
                json = body!.ToJsonString();
                break;
            case ("DELETE", var p) when p.StartsWith("tasks/"):
                Tasks.Remove(long.Parse(p["tasks/".Length..]));
                json = """{"message":"ok"}""";
                break;
            default:
                return new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("""{"message":"not found"}""") };
        }
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}

public sealed class SyncTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "taskunja-tests-" + Guid.NewGuid().ToString("N"));
    private readonly Store _store;
    private readonly TaskRepository _repo;
    private readonly FakeVikunja _server = new();
    private readonly SyncEngine _sync;

    public SyncTests()
    {
        _store = new Store(Path.Combine(_dir, "test.db"));
        _repo = new TaskRepository(_store);
        var client = new VikunjaClient("https://demo.local/api/v1/", () => "token", _server);
        _sync = new SyncEngine(_repo, () => client);
    }

    [Fact] public async Task PullStoresOpenTasksAndProjects()
    {
        _server.AddTask(1, "Open").AddTask(2, "Closed", done: true);
        Assert.Null(await _sync.SyncAsync());
        Assert.Equal(["Open"], _repo.Tasks().Select(t => t.Title));
        Assert.Equal(["Inbox"], _repo.Projects().Select(p => p.Title)); // pseudo project -1 is skipped
        Assert.Equal(1, _sync.ServerDefaultProjectId);

        // Data survives a restart
        var reloaded = new TaskRepository(_store);
        reloaded.Load();
        Assert.Equal("Open", reloaded.Tasks().Single().Title);
    }

    [Fact] public async Task CreatedOfflineIsPushedAndGetsServerId()
    {
        await _sync.SyncAsync();
        var temp = _repo.QuickAdd("Buy milk tomorrow *work !2");
        Assert.True(temp < 0);
        Assert.Equal(1, _repo.PendingCount());

        Assert.Null(await _sync.SyncAsync());
        var created = _repo.Tasks().Single();
        Assert.True(created.Id > 0);
        Assert.Equal(created.Id, _repo.Resolve(temp));
        Assert.Equal("Buy milk", created.Title);
        Assert.Equal(2, created.Priority);
        Assert.Equal(0, _repo.PendingCount());
        Assert.Contains(_server.Calls, c => c.EndsWith("/labels/bulk"));
    }

    [Fact] public async Task UpdateKeepsUnknownServerFields()
    {
        _server.AddTask(1, "Old title");
        await _sync.SyncAsync();
        var t = _repo.Get(1)!;
        _repo.Update(t with { Title = "New title", Priority = 3 });
        Assert.Null(await _sync.SyncAsync());
        Assert.Equal("New title", (string)_server.Tasks[1]["title"]!);
        Assert.Equal("keep me", (string)_server.Tasks[1]["custom_field"]!);
        Assert.False(_repo.Get(1)!.Dirty);
    }

    [Fact] public async Task DoneTaskDisappearsAfterSync()
    {
        _server.AddTask(1, "Finish me");
        await _sync.SyncAsync();
        _repo.SetDone(1, true);
        Assert.Null(await _sync.SyncAsync());
        Assert.True((bool)_server.Tasks[1]["done"]!);
        Assert.Empty(_repo.Tasks());
    }

    [Fact] public async Task SyncsInTheSameMillisecondAreToldApart()
    {
        await _sync.SyncAsync();
        for (var id = 1; id <= 300; id++)
        {
            _server.AddTask(id, "Short visit");
            await _sync.SyncAsync();
            _server.Tasks.Remove(id);
            await _sync.SyncAsync();
            Assert.Empty(_repo.Tasks());
        }
    }

    [Fact] public async Task DeleteIsPushed()
    {
        _server.AddTask(1, "Delete me");
        await _sync.SyncAsync();
        _repo.Delete(1);
        Assert.Null(await _sync.SyncAsync());
        Assert.False(_server.Tasks.ContainsKey(1));
        Assert.Empty(_repo.Tasks());
    }

    [Fact] public async Task OfflineKeepsChanges()
    {
        var offline = new SyncEngine(_repo, () => new VikunjaClient("https://127.0.0.1:9/api/v1/", () => "t"));
        _repo.AddProject(new Project { Id = 1, Title = "Inbox" });
        _repo.QuickAdd("Offline task");
        Assert.NotNull(await offline.SyncAsync());
        Assert.Equal(1, _repo.PendingCount());
    }

    // ---- changes on two devices ------------------------------------------------------------

    private static readonly DateTimeOffset Due = new(2027, 1, 5, 12, 0, 0, TimeSpan.Zero);

    [Fact] public async Task ChangesOfAnotherDeviceSurvive()
    {
        _server.AddTask(1, "Title");
        await _sync.SyncAsync();
        _repo.Update(_repo.Get(1)! with { DueDate = Due });
        _server.Tasks[1]["description"] = "written in the web app";
        _server.Tasks[1]["priority"] = 4;
        Assert.Null(await _sync.SyncAsync());
        Assert.Equal("written in the web app", (string)_server.Tasks[1]["description"]!);
        Assert.Equal(4, (int)_server.Tasks[1]["priority"]!);
        Assert.Equal(Due, Dates.Parse((string)_server.Tasks[1]["due_date"]!));
        Assert.Equal("written in the web app", _repo.Get(1)!.Description);
    }

    [Fact] public async Task SameFieldChangedTwiceKeepsTheLocalValue()
    {
        _server.AddTask(1, "Title");
        await _sync.SyncAsync();
        _repo.Update(_repo.Get(1)! with { Title = "Local" });
        _server.Tasks[1]["title"] = "Web";
        Assert.Null(await _sync.SyncAsync());
        Assert.Equal("Local", (string)_server.Tasks[1]["title"]!);
    }

    [Fact] public async Task LabelsOfAnotherDeviceSurvive()
    {
        _server.AddTask(1, "Title");
        _server.Tasks[1]["labels"] = JsonNode.Parse("""[{"id":7,"title":"work"},{"id":8,"title":"old"}]""");
        await _sync.SyncAsync();
        var t = _repo.Get(1)!;
        _repo.Update(t with { Labels = [t.Labels[0], new LabelRef(9, "local")] });
        _server.Tasks[1]["labels"] = JsonNode.Parse("""[{"id":7,"title":"work"},{"id":8,"title":"old"},{"id":10,"title":"web"}]""");
        Assert.Null(await _sync.SyncAsync());
        Assert.Equal([7L, 9L, 10L], _server.Tasks[1]["labels"]!.AsArray().Select(l => (long)l!["id"]!).Order());
    }

    [Fact] public async Task EditDuringTheSyncIsNotLost()
    {
        _server.AddTask(1, "Old");
        await _sync.SyncAsync();
        _repo.Update(_repo.Get(1)! with { Title = "New" });
        // Back to the old title while "New" is on its way to the server.
        _server.OnCall = c =>
        {
            if (c != "POST tasks/1") return;
            _server.OnCall = null;
            _repo.Update(_repo.Get(1)! with { Title = "Old" });
        };
        await _sync.SyncAsync();
        Assert.Equal("Old", _repo.Get(1)!.Title);
        Assert.Null(await _sync.SyncAsync());
        Assert.Equal("Old", (string)_server.Tasks[1]["title"]!);
        Assert.Equal(0, _repo.PendingCount());
    }

    [Fact] public async Task UndoAfterTheSyncReachesTheServer()
    {
        _server.AddTask(1, "Finish me");
        await _sync.SyncAsync();
        var before = _repo.Get(1)!;
        _repo.SetDone(1, true);
        await _sync.SyncAsync();
        Assert.Empty(_repo.Tasks());
        _repo.Undo(before);
        Assert.Null(await _sync.SyncAsync());
        Assert.False((bool)_server.Tasks[1]["done"]!);
        Assert.Equal("Finish me", _repo.Tasks().Single().Title);
    }

    [Fact] public async Task DraftOpenedBeforeTheSyncKeepsNewerChanges()
    {
        _server.AddTask(1, "Title");
        await _sync.SyncAsync();
        var opened = _repo.Get(1)!;
        _server.Tasks[1]["description"] = "web";
        await _sync.SyncAsync();
        _repo.Edit(opened, opened with { Title = "Typed meanwhile" });
        Assert.Null(await _sync.SyncAsync());
        Assert.Equal("Typed meanwhile", (string)_server.Tasks[1]["title"]!);
        Assert.Equal("web", (string)_server.Tasks[1]["description"]!);
    }

    [Fact] public async Task DoneTaskStillOpenInTheDetailsCanBeEdited()
    {
        _server.AddTask(1, "Finish me");
        await _sync.SyncAsync();
        _repo.SetDone(1, true);
        var opened = _repo.Get(1)!;
        await _sync.SyncAsync();
        _repo.Edit(opened, opened with { Description = "How it went" });
        Assert.Null(await _sync.SyncAsync());
        Assert.Equal("How it went", (string)_server.Tasks[1]["description"]!);
        Assert.True((bool)_server.Tasks[1]["done"]!);
    }

    // ---- changes the server refuses --------------------------------------------------------

    [Fact] public async Task RefusedChangeDoesNotBlockTheOthers()
    {
        _server.AddTask(1, "One").AddTask(2, "Two");
        await _sync.SyncAsync();
        _repo.Update(_repo.Get(2)! with { Title = "Two refused" });
        _repo.Update(_repo.Get(1)! with { Title = "One changed" });
        _server.Refuse["POST tasks/2"] = HttpStatusCode.Forbidden;
        _server.AddTask(3, "New in the web app");

        var error = Assert.IsType<RejectedException>(await _sync.SyncAsync());
        Assert.Equal((1, "Two refused", "refused"), (error.Count, error.TaskTitle, error.Message));
        Assert.Equal("One changed", (string)_server.Tasks[1]["title"]!);
        Assert.NotNull(_repo.Get(3));
        Assert.Equal("Two refused", _repo.Get(2)!.Title); // kept and tried again
        Assert.Equal(1, _repo.PendingCount());

        _server.Refuse.Clear();
        Assert.Null(await _sync.SyncAsync());
        Assert.Equal("Two refused", (string)_server.Tasks[2]["title"]!);
    }

    [Fact] public async Task NewTaskInDeletedProjectIsKept()
    {
        await _sync.SyncAsync();
        _repo.Create(new TaskItem { ProjectId = 9, Title = "Homeless" });
        _repo.QuickAdd("Fine");
        Assert.IsType<RejectedException>(await _sync.SyncAsync());
        Assert.Equal("Fine", (string)_server.Tasks.Values.Single()["title"]!);
        Assert.Equal("Homeless", _repo.Tasks().Single(t => t.IsLocalOnly).Title);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task ServerProblemsStopTheSync(HttpStatusCode status)
    {
        _server.AddTask(1, "One");
        await _sync.SyncAsync();
        _repo.Update(_repo.Get(1)! with { Title = "Changed" });
        _server.Refuse["GET tasks/1"] = _server.Refuse["POST tasks/1"] = status;
        Assert.Equal(status, Assert.IsType<ApiException>(await _sync.SyncAsync()).Status);
        Assert.Equal(1, _repo.PendingCount());
    }

    [Fact] public async Task TokenWithoutPermissionToReadSingleTasksStillSyncs()
    {
        _server.AddTask(1, "One");
        await _sync.SyncAsync();
        _repo.Update(_repo.Get(1)! with { Title = "Changed" });
        _server.Refuse["GET tasks/1"] = HttpStatusCode.Unauthorized;
        Assert.Null(await _sync.SyncAsync());
        Assert.Equal("Changed", (string)_server.Tasks[1]["title"]!);
    }

    [Fact] public async Task FailedLabelsDoNotCreateTheTaskTwice()
    {
        await _sync.SyncAsync();
        _repo.QuickAdd("Buy milk *work");
        _server.Refuse["POST tasks/100/labels/bulk"] = HttpStatusCode.InternalServerError;
        Assert.IsType<RejectedException>(await _sync.SyncAsync());
        _server.Refuse.Clear();
        Assert.Null(await _sync.SyncAsync());
        Assert.Equal([100L], _server.Tasks.Keys);
        Assert.Equal(7, (long)_server.Tasks[100]["labels"]![0]!["id"]!);
        Assert.Equal("work", _repo.Tasks().Single().Labels.Single().Title);
    }

    [Fact] public async Task TaskDeletedElsewhereDisappears()
    {
        _server.AddTask(1, "Gone");
        await _sync.SyncAsync();
        _repo.Update(_repo.Get(1)! with { Title = "Changed" });
        _server.Tasks.Remove(1);
        Assert.Null(await _sync.SyncAsync());
        Assert.Empty(_repo.Tasks());
    }

    public void Dispose()
    {
        _store.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }
}
