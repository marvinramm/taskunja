using System.Text.RegularExpressions;

namespace Taskunja.Core.Logic;

/// <summary>
/// Vikunja style "Quick Add Magic" (same rules as the Android app):
/// <c>*label</c>, <c>*"two words"</c>, <c>+project</c>, <c>!1</c>…<c>!5</c>, dates (today, morgen, monday, 24.12., 2026-12-24, in 3 days…),
/// times (6pm, 18:30, um 18 Uhr) and repeats (daily, jede Woche, every 3 days, monthly…).
/// All patterns are generated at compile time.
/// </summary>
public static partial class QuickAddParser
{
    public sealed record Result(
        string Title,
        DateTime? DueDate = null,
        IReadOnlyList<string>? Labels = null,
        string? Project = null,
        int Priority = 0,
        long RepeatAfterSeconds = 0,
        int RepeatMode = 0);

    private const long Day = 86_400;
    private const string B = @"(?<![\p{L}\d])";
    private const string E = @"(?![\p{L}\d])";
    private const string Prep = @"(?:(?:am|an|on|bis|by|until|ab|due|fällig)\s+)?";
    private const string Weekdays = "montag|monday|dienstag|tuesday|mittwoch|wednesday|donnerstag|thursday|freitag|friday|samstag|saturday|sonntag|sunday";
    private const RegexOptions Ci = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"(?<=\s)\*(?:""([^""]+)""|(\S+))")] private static partial Regex LabelRx();
    [GeneratedRegex(@"(?<=\s)\+(?:""([^""]+)""|(\S+))")] private static partial Regex ProjectRx();
    [GeneratedRegex(@"(?<=\s)!([1-5])" + E)] private static partial Regex PriorityRx();
    [GeneratedRegex(B + @"(?:alle|every)\s+(\d+)\s+(tage|days|wochen|weeks|monate|months|stunden|hours)" + E, Ci)] private static partial Regex EveryNRx();
    [GeneratedRegex(B + @"(?:täglich|daily|jeden\s+tag|every\s+day)" + E, Ci)] private static partial Regex DailyRx();
    [GeneratedRegex(B + @"(?:wöchentlich|weekly|jede\s+woche|every\s+week)" + E, Ci)] private static partial Regex WeeklyRx();
    [GeneratedRegex(B + @"(?:monatlich|monthly|jeden\s+monat|every\s+month)" + E, Ci)] private static partial Regex MonthlyRx();
    [GeneratedRegex(B + @"(?:jährlich|yearly|annually|jedes\s+jahr|every\s+year)" + E, Ci)] private static partial Regex YearlyRx();
    [GeneratedRegex(B + Prep + @"(\d{4})-(\d{1,2})-(\d{1,2})" + E, Ci)] private static partial Regex IsoDateRx();
    [GeneratedRegex(B + Prep + @"(\d{1,2})\.(\d{1,2})\.(\d{2,4})?(?!\d)", Ci)] private static partial Regex DotDateRx();
    [GeneratedRegex(B + Prep + @"in\s+(\d+)\s+(tagen|tag|days?|wochen|woche|weeks?|monaten|monat|months?)" + E, Ci)] private static partial Regex InNRx();
    [GeneratedRegex(B + @"(?:übermorgen|day\s+after\s+tomorrow|pasado\s+mañana|après-demain|dopodomani|overmorgen|depois\s+de\s+amanhã|pojutrze)" + E, Ci)] private static partial Regex DayAfterRx();
    [GeneratedRegex(B + @"(?:heute\s+abend|tonight)" + E, Ci)] private static partial Regex TonightRx();
    [GeneratedRegex(B + @"(?:heute|today|hoy|aujourd['’]hui|oggi|vandaag|hoje|dzisiaj|dziś)" + E, Ci)] private static partial Regex TodayRx();
    [GeneratedRegex(B + @"(?:morgen|tomorrow|mañana|demain|domani|amanhã|jutro)" + E, Ci)] private static partial Regex TomorrowRx();
    [GeneratedRegex(B + @"(?:nächste\s+woche|next\s+week)" + E, Ci)] private static partial Regex NextWeekRx();
    [GeneratedRegex(B + @"(?:nächsten\s+monat|next\s+month)" + E, Ci)] private static partial Regex NextMonthRx();
    [GeneratedRegex(B + @"(?:(?:dieses|am)\s+)?(?:wochenende|this\s+weekend|weekend)" + E, Ci)] private static partial Regex WeekendRx();
    [GeneratedRegex(B + Prep + @"(?:(?:nächsten|nächster|kommenden|next|this)\s+)?(" + Weekdays + ")" + E, Ci)] private static partial Regex WeekdayRx();
    [GeneratedRegex(B + @"(?:(?:um|at)\s+)?(\d{1,2})(?::(\d{2}))?\s*(am|pm)" + E, Ci)] private static partial Regex AmPmRx();
    [GeneratedRegex(B + @"(?:(?:um|at)\s+)?(\d{1,2}):(\d{2})(?:\s*uhr)?" + E, Ci)] private static partial Regex ClockRx();
    [GeneratedRegex(B + @"(?:um\s+)?(\d{1,2})\s*uhr" + E, Ci)] private static partial Regex UhrRx();
    [GeneratedRegex(B + @"(?:um|at)\s+(\d{1,2})" + E, Ci)] private static partial Regex AtHourRx();
    [GeneratedRegex(@"\s+")] private static partial Regex SpacesRx();

    private static DayOfWeek ParseWeekday(string s) => s.ToLowerInvariant() switch
    {
        "montag" or "monday" => DayOfWeek.Monday,
        "dienstag" or "tuesday" => DayOfWeek.Tuesday,
        "mittwoch" or "wednesday" => DayOfWeek.Wednesday,
        "donnerstag" or "thursday" => DayOfWeek.Thursday,
        "freitag" or "friday" => DayOfWeek.Friday,
        "samstag" or "saturday" => DayOfWeek.Saturday,
        _ => DayOfWeek.Sunday,
    };

    private static DateOnly Next(DateOnly from, DayOfWeek day, bool orSame)
    {
        var diff = ((int)day - (int)from.DayOfWeek + 7) % 7;
        if (diff == 0 && !orSame) diff = 7;
        return from.AddDays(diff);
    }

    public static Result Parse(string input, DateTime? now = null, TimeOnly? defaultTime = null)
    {
        var current = now ?? DateTime.Now;
        var today = DateOnly.FromDateTime(current);
        var text = " " + input + " ";
        var labels = new List<string>();
        string? project = null;
        var priority = 0;
        long repeatAfter = 0;
        var repeatMode = 0;
        DateOnly? date = null;
        TimeOnly? time = null;

        // Applies the regex repeatedly; matches the handler accepts are cut out of the text.
        void Consume(Regex rx, Func<Match, bool> handler)
        {
            var start = 0;
            while (start < text.Length)
            {
                var m = rx.Match(text, start);
                if (!m.Success) return;
                if (handler(m))
                {
                    text = string.Concat(text.AsSpan(0, m.Index), " ", text.AsSpan(m.Index + m.Length));
                    start = m.Index;
                }
                else start = m.Index + Math.Max(m.Length, 1);
            }
        }

        static string Quoted(Match m) => (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim();

        Consume(LabelRx(), m => { labels.Add(Quoted(m)); return true; });
        Consume(ProjectRx(), m => { project = Quoted(m); return true; });
        Consume(PriorityRx(), m => { priority = int.Parse(m.Groups[1].Value); return true; });

        Consume(EveryNRx(), m =>
        {
            var n = long.Parse(m.Groups[1].Value);
            repeatAfter = m.Groups[2].Value.ToLowerInvariant() switch
            {
                "tage" or "days" => n * Day,
                "wochen" or "weeks" => n * 7 * Day,
                "monate" or "months" => n * 30 * Day,
                _ => n * 3600,
            };
            return true;
        });
        Consume(DailyRx(), _ => { repeatAfter = Day; return true; });
        Consume(WeeklyRx(), _ => { repeatAfter = 7 * Day; return true; });
        Consume(MonthlyRx(), _ => { repeatMode = 1; repeatAfter = 0; return true; });
        Consume(YearlyRx(), _ => { repeatAfter = 365 * Day; return true; });

        Consume(IsoDateRx(), m =>
        {
            try { date = new DateOnly(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)); return true; }
            catch (ArgumentOutOfRangeException) { return false; }
        });
        Consume(DotDateRx(), m =>
        {
            var d = int.Parse(m.Groups[1].Value);
            var mo = int.Parse(m.Groups[2].Value);
            var yRaw = m.Groups[3].Success ? m.Groups[3].Value : "";
            var y = today.Year;
            if (yRaw.Length > 0)
            {
                y = int.Parse(yRaw);
                if (y < 100) y += 2000;
            }
            try
            {
                var parsed = new DateOnly(y, mo, d);
                if (yRaw.Length == 0 && parsed < today) parsed = parsed.AddYears(1);
                date = parsed;
                return true;
            }
            catch (ArgumentOutOfRangeException) { return false; }
        });

        Consume(InNRx(), m =>
        {
            var n = int.Parse(m.Groups[1].Value);
            date = char.ToLowerInvariant(m.Groups[2].Value[0]) switch
            {
                't' or 'd' => today.AddDays(n),
                'w' => today.AddDays(7 * n),
                _ => today.AddMonths(n),
            };
            return true;
        });
        Consume(DayAfterRx(), _ => { date = today.AddDays(2); return true; });
        Consume(TonightRx(), _ => { date = today; time ??= new TimeOnly(19, 0); return true; });
        Consume(TodayRx(), _ => { date = today; return true; });
        Consume(TomorrowRx(), _ => { date = today.AddDays(1); return true; });
        Consume(NextWeekRx(), _ => { date = today.AddDays(7); return true; });
        Consume(NextMonthRx(), _ => { date = today.AddMonths(1); return true; });
        Consume(WeekendRx(), _ => { date = Next(today, DayOfWeek.Saturday, orSame: true); return true; });
        Consume(WeekdayRx(), m => { date = Next(today, ParseWeekday(m.Groups[1].Value), orSame: false); return true; });

        Consume(AmPmRx(), m =>
        {
            var h = int.Parse(m.Groups[1].Value);
            var min = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
            if (h > 12 || min > 59) return false;
            if (h == 12) h = 0;
            if (m.Groups[3].Value.Equals("pm", StringComparison.OrdinalIgnoreCase)) h += 12;
            time = new TimeOnly(h, min);
            return true;
        });
        Consume(ClockRx(), m =>
        {
            var h = int.Parse(m.Groups[1].Value);
            var min = int.Parse(m.Groups[2].Value);
            if (h > 23 || min > 59) return false;
            time = new TimeOnly(h, min);
            return true;
        });
        Consume(UhrRx(), m =>
        {
            var h = int.Parse(m.Groups[1].Value);
            if (h > 23) return false;
            time = new TimeOnly(h, 0);
            return true;
        });
        Consume(AtHourRx(), m =>
        {
            var h = int.Parse(m.Groups[1].Value);
            if (h > 23) return false;
            time = new TimeOnly(h, 0);
            return true;
        });

        if (date is null && (repeatAfter > 0 || repeatMode == 1)) date = today;
        if (date is null && time is { } t) date = t > TimeOnly.FromDateTime(current) ? today : today.AddDays(1);
        DateTime? due = date is { } dd ? dd.ToDateTime(time ?? defaultTime ?? new TimeOnly(12, 0)) : null;

        return new Result(
            Title: SpacesRx().Replace(text, " ").Trim(),
            DueDate: due,
            Labels: labels.Distinct().ToList(),
            Project: project,
            Priority: priority,
            RepeatAfterSeconds: repeatAfter,
            RepeatMode: repeatMode);
    }
}
