using System.Globalization;
#if WINDOWS
using Microsoft.Windows.ApplicationModel.Resources;
#endif

namespace Taskunja.App.Services;

/// <summary>
/// Localized strings (generated from tools/strings.py). Uses the system language unless the user picked one.
/// Usable from XAML via x:Bind: <c>Text="{x:Bind svc:L.S('tab_today')}"</c>.
/// </summary>
public static partial class L
{
#if WINDOWS
    private static ResourceMap? _map;
    private static ResourceContext? _ctx;
#endif

    public static string[] Supported { get; } = ["en-US", "de", "es", "fr", "it", "nl", "pt-BR", "pl"];

#if WINDOWS
    public static void Init(string language)
    {
        var rm = new ResourceManager();
        _map = rm.MainResourceMap.GetSubtree("Resources");
        _ctx = rm.CreateResourceContext();
        if (!string.IsNullOrEmpty(language))
        {
            _ctx.QualifierValues["Language"] = language;
            var culture = CultureInfo.GetCultureInfo(language);
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }
    }

    public static string S(string key)
    {
        try { return _map?.GetValue(key, _ctx)?.ValueAsString ?? key; }
        catch (Exception) { return key; }
    }
#endif

    public static string F(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, S(key), args);

    public static string Plural(string key, int n) => F(n == 1 ? key + "_one" : key + "_other", n);

    public static string NativeName(string tag)
    {
        var c = CultureInfo.GetCultureInfo(tag);
        var name = c.NativeName;
        return name.Length > 0 ? char.ToUpper(name[0], c) + name[1..] : tag;
    }

    // ---- dates ---------------------------------------------------------------------------

    private static string Cap(string s) => s.Length > 0 ? char.ToUpper(s[0], CultureInfo.CurrentCulture) + s[1..] : s;

    public static bool HasTime(DateTimeOffset d)
    {
        var t = d.LocalDateTime.TimeOfDay;
        return !(t == TimeSpan.Zero || (t.Hours == 23 && t.Minutes == 59));
    }

    public static string Time(DateTimeOffset d) => d.LocalDateTime.ToString("t", CultureInfo.CurrentCulture);

    /// <summary>"Today 18:00", "Tomorrow", "Friday", "Mon, Dec 3" – localized.</summary>
    public static string Friendly(DateTimeOffset value)
    {
        var dt = value.LocalDateTime;
        var days = (DateOnly.FromDateTime(dt).DayNumber - DateOnly.FromDateTime(DateTime.Now).DayNumber);
        var c = CultureInfo.CurrentCulture;
        var label = days switch
        {
            0 => S("tab_today"),
            1 => S("tomorrow"),
            -1 => S("win_yesterday"),
            >= 2 and <= 6 => Cap(dt.ToString("dddd", c)),
            _ when dt.Year == DateTime.Now.Year => Cap(dt.ToString("ddd", c)) + ", " + dt.ToString(c.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM"), c),
            _ => dt.ToString("d", c),
        };
        return HasTime(value) ? $"{label} {Time(value)}" : label;
    }

    /// <summary>"Wednesday, December 2" in the current language.</summary>
    public static string LongDate(DateOnly day)
    {
        var c = CultureInfo.CurrentCulture;
        var dt = day.ToDateTime(TimeOnly.MinValue);
        return Cap(dt.ToString("dddd", c)) + ", " + dt.ToString(c.DateTimeFormat.MonthDayPattern, c);
    }

    public static string DayHeader(DateOnly day)
    {
        var text = LongDate(day);
        var diff = day.DayNumber - DateOnly.FromDateTime(DateTime.Now).DayNumber;
        return diff switch
        {
            0 => $"{S("tab_today")} · {text}",
            1 => $"{S("tomorrow")} · {text}",
            _ => text,
        };
    }
}
