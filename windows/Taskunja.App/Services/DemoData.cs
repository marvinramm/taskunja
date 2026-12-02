using Taskunja.Core;
using Taskunja.Core.Data;

namespace Taskunja.App.Services;

/// <summary>
/// Sample data for "Taskunja.exe --demo": try the app (and render screenshots) without a Vikunja server.
/// Uses its own data folder and never talks to the network.
/// </summary>
public static class DemoData
{
    public static void Seed(Store store, SettingsStore settings)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        DateTimeOffset At(int days, int h = 12, int m = 0) => new(today.AddDays(days).ToDateTime(new TimeOnly(h, m), DateTimeKind.Local));

        var home = new Project { Id = 1, Title = "Home", HexColor = "43a047", Position = 1, IsFavorite = true };
        var work = new Project { Id = 2, Title = "Work", HexColor = "4f46e5", Position = 2 };
        var web = new Project { Id = 3, Title = "Website relaunch", HexColor = "8e24aa", ParentId = 2, Position = 1 };
        var shop = new Project { Id = 4, Title = "Shopping", HexColor = "fb8c00", Position = 3 };
        var fit = new Project { Id = 5, Title = "Fitness", HexColor = "00897b", Position = 4 };
        var trip = new Project { Id = 6, Title = "Trip to Lisbon", HexColor = "039be5", Position = 5 };
        store.ReplaceProjects([home, work, web, shop, fit, trip]);

        LabelRef urgent = new(1, "urgent", "e53935"), errands = new(2, "errands", "fb8c00"), ideas = new(3, "ideas", "8e24aa"),
            meeting = new(4, "meeting", "039be5"), health = new(5, "health", "43a047");
        store.ReplaceLabels([.. new[] { urgent, errands, ideas, meeting, health }.Select(l => new Label(l.Id, l.Title, l.HexColor))]);

        TaskItem T(long id, Project p, string title, DateTimeOffset? due = null, int prio = 0, LabelRef[]? labels = null,
            bool fav = false, long repeat = 0, int comments = 0, int attachments = 0, double progress = 0, string desc = "", Reminder[]? reminders = null) => new()
        {
            Id = id, ProjectId = p.Id, Title = title, DueDate = due, Priority = prio, Labels = labels ?? [], IsFavorite = fav,
            RepeatAfter = repeat, CommentCount = comments, AttachmentCount = attachments, PercentDone = progress,
            Description = desc, Reminders = reminders ?? [], Identifier = "#" + id, Created = At(-10), Updated = At(-1),
        };

        store.UpsertTasks(
        [
            T(101, work, "Send invoice to Müller GmbH", At(-1, 17), 4, [urgent]),
            T(102, home, "Water the plants", At(-1, 9), repeat: 3 * 86_400),
            T(103, work, "Prepare quarterly report", At(0, 10), 3, [meeting], comments: 3, attachments: 2, progress: 0.6,
                desc: "<p>Revenue, churn and the new onboarding numbers.</p><p>Ask Sam for the marketing slides.</p>",
                reminders: [new Reminder(RelativePeriod: -3600, RelativeTo: "due_date")]),
            T(104, shop, "Buy oat milk & coffee beans", At(0, 18), labels: [errands]),
            T(105, fit, "Evening run – 5 km", At(0, 19, 30), labels: [health], repeat: 2 * 86_400),
            T(106, web, "Review new landing page design", At(0, 15), 2, comments: 5, fav: true),
            T(107, home, "Call grandma", At(1, 18), reminders: [new Reminder(Absolute: At(1, 17, 45))]),
            T(108, trip, "Book flight to Lisbon", At(2, 12), 3, fav: true),
            T(109, web, "Write release notes", At(3, 9), labels: [ideas]),
            T(110, work, "Team retro", At(4, 14), labels: [meeting], repeat: 14 * 86_400),
            T(111, shop, "Pick up parcel at post office", At(5, 11), labels: [errands]),
            T(112, fit, "Renew gym membership", At(9, 12)),
            T(113, trip, "Pack camera & chargers", At(12, 20)),
            T(114, home, "Fix the squeaky door", prio: 1),
            T(115, web, "Collect ideas for the blog", labels: [ideas], fav: true),
            T(116, work, "Clean up the shared drive"),
            T(117, trip, "Lisbon 🌞") with { StartDate = At(15, 8), EndDate = At(19, 20) },
            T(118, work, "Conference talk rehearsal", At(7, 16), 2, [meeting]),
            T(119, home, "Pay rent", At(17, 9), 3, repeat: 30 * 86_400),
            T(120, web, "Launch new website 🚀", At(21, 10), 4, [urgent], fav: true),
            T(121, fit, "Yoga class", At(8, 18, 30), labels: [health]),
            T(122, shop, "Birthday present for Sam", At(11, 12), labels: [errands]),
        ]);

        settings.SetSession(new Session("https://tasks.example.com/api/v1/", "demo", 0, "alex", "Alex Morgan"));
        settings.Update(s =>
        {
            s.DefaultProjectId = 1;
            s.LastSync = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            s.CloseToTray = false;
            s.GlobalHotkey = false;
        });
    }
}
