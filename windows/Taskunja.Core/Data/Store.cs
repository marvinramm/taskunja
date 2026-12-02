using System.Text.Json;
using Microsoft.Data.Sqlite;
using Taskunja.Core.Api;

namespace Taskunja.Core.Data;

/// <summary>
/// SQLite persistence. A single connection is kept open (WAL mode) and all access is serialized,
/// which is the fastest setup for a single-user desktop app. Callers run it off the UI thread.
/// </summary>
public sealed class Store : IDisposable
{
    private const int SchemaVersion = 1;
    private readonly SqliteConnection _db;
    private readonly Lock _lock = new();

    public Store(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        _db.Open();
        Exec("PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA temp_store=MEMORY; PRAGMA cache_size=-4000;");
        Migrate();
    }

    private void Exec(string sql)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private void Migrate()
    {
        using var get = _db.CreateCommand();
        get.CommandText = "PRAGMA user_version";
        var version = Convert.ToInt32(get.ExecuteScalar());
        if (version == SchemaVersion) return;
        Exec("""
            DROP TABLE IF EXISTS tasks; DROP TABLE IF EXISTS projects; DROP TABLE IF EXISTS labels;
            CREATE TABLE tasks (
              id INTEGER PRIMARY KEY, project_id INTEGER NOT NULL, title TEXT NOT NULL, description TEXT NOT NULL,
              done INTEGER NOT NULL, done_at INTEGER, due INTEGER, start INTEGER, end_date INTEGER,
              priority INTEGER NOT NULL, percent REAL NOT NULL, hex TEXT NOT NULL, favorite INTEGER NOT NULL,
              repeat_after INTEGER NOT NULL, repeat_mode INTEGER NOT NULL, bucket_id INTEGER NOT NULL, position REAL NOT NULL,
              identifier TEXT NOT NULL, idx INTEGER NOT NULL, labels TEXT NOT NULL, reminders TEXT NOT NULL,
              comment_count INTEGER NOT NULL, attachment_count INTEGER NOT NULL, created INTEGER, updated INTEGER,
              raw TEXT, dirty INTEGER NOT NULL, labels_dirty INTEGER NOT NULL, pending_delete INTEGER NOT NULL, sync_stamp INTEGER NOT NULL);
            CREATE INDEX ix_tasks_project ON tasks(project_id);
            CREATE INDEX ix_tasks_due ON tasks(due);
            CREATE TABLE projects (
              id INTEGER PRIMARY KEY, title TEXT NOT NULL, description TEXT NOT NULL, identifier TEXT NOT NULL, hex TEXT NOT NULL,
              parent_id INTEGER NOT NULL, archived INTEGER NOT NULL, favorite INTEGER NOT NULL, position REAL NOT NULL,
              list_view INTEGER NOT NULL, kanban_view INTEGER NOT NULL, done_bucket INTEGER NOT NULL, sync_stamp INTEGER NOT NULL);
            CREATE TABLE labels (id INTEGER PRIMARY KEY, title TEXT NOT NULL, hex TEXT NOT NULL, description TEXT NOT NULL, sync_stamp INTEGER NOT NULL);
            """);
        Exec($"PRAGMA user_version = {SchemaVersion}");
    }

    // ---- helpers -------------------------------------------------------------------------

    private static object Ms(DateTimeOffset? d) => d is null ? DBNull.Value : d.Value.ToUnixTimeMilliseconds();

    private static DateTimeOffset? FromMs(SqliteDataReader r, int i) =>
        r.IsDBNull(i) ? null : DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(i)).ToLocalTime();

    private static string EncodeLabels(IReadOnlyList<LabelRef> labels) =>
        labels.Count == 0 ? "[]" : JsonSerializer.Serialize(labels.ToList(), ApiJson.Default.ListLabelRef);

    private static IReadOnlyList<LabelRef> DecodeLabels(string s) =>
        s == "[]" ? [] : JsonSerializer.Deserialize(s, ApiJson.Default.ListLabelRef) ?? [];

    private static string EncodeReminders(IReadOnlyList<Reminder> list) => list.Count == 0 ? "[]" :
        JsonSerializer.Serialize(list.Select(r => new StoredReminder
        {
            Absolute = r.Absolute is null ? null : Dates.Format(r.Absolute.Value),
            RelativePeriod = r.RelativePeriod,
            RelativeTo = r.RelativeTo,
        }).ToList(), ApiJson.Default.ListStoredReminder);

    private static IReadOnlyList<Reminder> DecodeReminders(string s) => s == "[]" ? [] :
        (JsonSerializer.Deserialize(s, ApiJson.Default.ListStoredReminder) ?? [])
        .Select(r => new Reminder(Dates.Parse(r.Absolute), r.RelativePeriod, r.RelativeTo)).ToList();

    // ---- tasks ---------------------------------------------------------------------------

    private const string TaskColumns =
        "id,project_id,title,description,done,done_at,due,start,end_date,priority,percent,hex,favorite,repeat_after,repeat_mode," +
        "bucket_id,position,identifier,idx,labels,reminders,comment_count,attachment_count,created,updated,raw,dirty,labels_dirty,pending_delete,sync_stamp";

    private static TaskItem ReadTask(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        ProjectId = r.GetInt64(1),
        Title = r.GetString(2),
        Description = r.GetString(3),
        Done = r.GetBoolean(4),
        DoneAt = FromMs(r, 5),
        DueDate = FromMs(r, 6),
        StartDate = FromMs(r, 7),
        EndDate = FromMs(r, 8),
        Priority = r.GetInt32(9),
        PercentDone = r.GetDouble(10),
        HexColor = r.GetString(11),
        IsFavorite = r.GetBoolean(12),
        RepeatAfter = r.GetInt64(13),
        RepeatMode = r.GetInt32(14),
        BucketId = r.GetInt64(15),
        Position = r.GetDouble(16),
        Identifier = r.GetString(17),
        Index = r.GetInt64(18),
        Labels = DecodeLabels(r.GetString(19)),
        Reminders = DecodeReminders(r.GetString(20)),
        CommentCount = r.GetInt32(21),
        AttachmentCount = r.GetInt32(22),
        Created = FromMs(r, 23),
        Updated = FromMs(r, 24),
        Raw = r.IsDBNull(25) ? null : r.GetString(25),
        Dirty = r.GetBoolean(26),
        LabelsDirty = r.GetBoolean(27),
        PendingDelete = r.GetBoolean(28),
        SyncStamp = r.GetInt64(29),
    };

    public List<TaskItem> LoadTasks()
    {
        lock (_lock)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = $"SELECT {TaskColumns} FROM tasks";
            using var r = cmd.ExecuteReader();
            var list = new List<TaskItem>();
            while (r.Read()) list.Add(ReadTask(r));
            return list;
        }
    }

    public void UpsertTasks(IEnumerable<TaskItem> tasks)
    {
        lock (_lock)
        {
            using var tx = _db.BeginTransaction();
            using var cmd = _db.CreateCommand();
            cmd.Transaction = tx;
            var names = TaskColumns.Split(',');
            cmd.CommandText = $"INSERT OR REPLACE INTO tasks ({TaskColumns}) VALUES ({string.Join(',', names.Select(n => "$" + n))})";
            var p = names.ToDictionary(n => n, n => cmd.Parameters.Add(new SqliteParameter("$" + n, DBNull.Value)));
            cmd.Prepare();
            foreach (var t in tasks)
            {
                p["id"].Value = t.Id;
                p["project_id"].Value = t.ProjectId;
                p["title"].Value = t.Title;
                p["description"].Value = t.Description;
                p["done"].Value = t.Done;
                p["done_at"].Value = Ms(t.DoneAt);
                p["due"].Value = Ms(t.DueDate);
                p["start"].Value = Ms(t.StartDate);
                p["end_date"].Value = Ms(t.EndDate);
                p["priority"].Value = t.Priority;
                p["percent"].Value = t.PercentDone;
                p["hex"].Value = t.HexColor;
                p["favorite"].Value = t.IsFavorite;
                p["repeat_after"].Value = t.RepeatAfter;
                p["repeat_mode"].Value = t.RepeatMode;
                p["bucket_id"].Value = t.BucketId;
                p["position"].Value = t.Position;
                p["identifier"].Value = t.Identifier;
                p["idx"].Value = t.Index;
                p["labels"].Value = EncodeLabels(t.Labels);
                p["reminders"].Value = EncodeReminders(t.Reminders);
                p["comment_count"].Value = t.CommentCount;
                p["attachment_count"].Value = t.AttachmentCount;
                p["created"].Value = Ms(t.Created);
                p["updated"].Value = Ms(t.Updated);
                p["raw"].Value = (object?)t.Raw ?? DBNull.Value;
                p["dirty"].Value = t.Dirty;
                p["labels_dirty"].Value = t.LabelsDirty;
                p["pending_delete"].Value = t.PendingDelete;
                p["sync_stamp"].Value = t.SyncStamp;
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    public void UpsertTask(TaskItem task) => UpsertTasks([task]);

    public void DeleteTask(long id)
    {
        lock (_lock)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "DELETE FROM tasks WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>Removes synced tasks that were not part of the latest pull (completed or deleted elsewhere).</summary>
    public void DeleteStaleTasks(long stamp)
    {
        lock (_lock)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "DELETE FROM tasks WHERE id > 0 AND sync_stamp != $s AND dirty = 0 AND labels_dirty = 0 AND pending_delete = 0";
            cmd.Parameters.AddWithValue("$s", stamp);
            cmd.ExecuteNonQuery();
        }
    }

    // ---- projects & labels ---------------------------------------------------------------

    public List<Project> LoadProjects()
    {
        lock (_lock)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT id,title,description,identifier,hex,parent_id,archived,favorite,position,list_view,kanban_view,done_bucket FROM projects";
            using var r = cmd.ExecuteReader();
            var list = new List<Project>();
            while (r.Read())
            {
                list.Add(new Project
                {
                    Id = r.GetInt64(0), Title = r.GetString(1), Description = r.GetString(2), Identifier = r.GetString(3),
                    HexColor = r.GetString(4), ParentId = r.GetInt64(5), IsArchived = r.GetBoolean(6), IsFavorite = r.GetBoolean(7),
                    Position = r.GetDouble(8), ListViewId = r.GetInt64(9), KanbanViewId = r.GetInt64(10), DoneBucketId = r.GetInt64(11),
                });
            }
            return list;
        }
    }

    public void ReplaceProjects(IReadOnlyList<Project> projects)
    {
        lock (_lock)
        {
            using var tx = _db.BeginTransaction();
            using (var del = _db.CreateCommand()) { del.Transaction = tx; del.CommandText = "DELETE FROM projects"; del.ExecuteNonQuery(); }
            using var cmd = _db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO projects VALUES ($id,$t,$d,$i,$h,$p,$a,$f,$pos,$lv,$kv,$db,0)";
            string[] names = ["$id", "$t", "$d", "$i", "$h", "$p", "$a", "$f", "$pos", "$lv", "$kv", "$db"];
            var ps = names.Select(n => cmd.Parameters.Add(new SqliteParameter(n, DBNull.Value))).ToArray();
            cmd.Prepare();
            foreach (var p in projects)
            {
                object[] v = [p.Id, p.Title, p.Description, p.Identifier, p.HexColor, p.ParentId, p.IsArchived, p.IsFavorite, p.Position, p.ListViewId, p.KanbanViewId, p.DoneBucketId];
                for (var i = 0; i < v.Length; i++) ps[i].Value = v[i];
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    public void AddProject(Project p)
    {
        var all = LoadProjects();
        all.RemoveAll(x => x.Id == p.Id);
        all.Add(p);
        ReplaceProjects(all);
    }

    public List<Label> LoadLabels()
    {
        lock (_lock)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT id,title,hex,description FROM labels ORDER BY title COLLATE NOCASE";
            using var r = cmd.ExecuteReader();
            var list = new List<Label>();
            while (r.Read()) list.Add(new Label(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3)));
            return list;
        }
    }

    public void ReplaceLabels(IReadOnlyList<Label> labels)
    {
        lock (_lock)
        {
            using var tx = _db.BeginTransaction();
            using (var del = _db.CreateCommand()) { del.Transaction = tx; del.CommandText = "DELETE FROM labels"; del.ExecuteNonQuery(); }
            using var cmd = _db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO labels VALUES ($id,$t,$h,$d,0)";
            var id = cmd.Parameters.Add(new SqliteParameter("$id", DBNull.Value));
            var t = cmd.Parameters.Add(new SqliteParameter("$t", DBNull.Value));
            var h = cmd.Parameters.Add(new SqliteParameter("$h", DBNull.Value));
            var d = cmd.Parameters.Add(new SqliteParameter("$d", DBNull.Value));
            cmd.Prepare();
            foreach (var l in labels)
            {
                id.Value = l.Id; t.Value = l.Title; h.Value = l.HexColor; d.Value = l.Description;
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    public void ClearAll()
    {
        lock (_lock) Exec("DELETE FROM tasks; DELETE FROM projects; DELETE FROM labels;");
    }

    public void Dispose()
    {
        lock (_lock) _db.Dispose();
    }
}
