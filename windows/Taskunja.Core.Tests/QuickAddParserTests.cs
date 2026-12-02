using Taskunja.Core.Logic;

namespace Taskunja.Core.Tests;

public class QuickAddParserTests
{
    // Tuesday, 1 Dec 2026, 10:00
    private static readonly DateTime Now = new(2026, 12, 1, 10, 0, 0);
    private static QuickAddParser.Result P(string s) => QuickAddParser.Parse(s, Now);

    [Fact] public void PlainTitle()
    {
        var r = P("Milch kaufen");
        Assert.Equal("Milch kaufen", r.Title);
        Assert.Null(r.DueDate);
    }

    [Fact] public void LabelsProjectPriority()
    {
        var r = P("Einkaufen *haushalt *\"wichtig dringend\" +Privat !3");
        Assert.Equal("Einkaufen", r.Title);
        Assert.Equal(["haushalt", "wichtig dringend"], r.Labels);
        Assert.Equal("Privat", r.Project);
        Assert.Equal(3, r.Priority);
    }

    [Fact] public void TomorrowWithTime()
    {
        var r = P("Arzt anrufen morgen um 18 Uhr");
        Assert.Equal("Arzt anrufen", r.Title);
        Assert.Equal(new DateTime(2026, 12, 2, 18, 0, 0), r.DueDate);
    }

    [Fact] public void UebermorgenNotMorgen() => Assert.Equal(new DateTime(2026, 12, 3, 12, 0, 0), P("Paket abholen übermorgen").DueDate);

    [Fact] public void EnglishWeekdayAndPm()
    {
        var r = P("Call Bob on friday at 6pm");
        Assert.Equal("Call Bob", r.Title);
        Assert.Equal(new DateTime(2026, 12, 4, 18, 0, 0), r.DueDate);
    }

    [Fact] public void GermanDate()
    {
        var r = P("Geschenke 24.12. 9:30");
        Assert.Equal("Geschenke", r.Title);
        Assert.Equal(new DateTime(2026, 12, 24, 9, 30, 0), r.DueDate);
    }

    [Fact] public void PastDateRollsToNextYear() => Assert.Equal(new DateTime(2027, 3, 15, 12, 0, 0), P("Steuer 15.03.").DueDate);

    [Fact] public void IsoDate() => Assert.Equal(new DateTime(2027, 1, 5, 12, 0, 0), P("Release 2027-01-05").DueDate);

    [Fact] public void InDays() => Assert.Equal(new DateTime(2026, 12, 4, 12, 0, 0), P("Report in 3 Tagen").DueDate);

    [Fact] public void RepeatingDefaultsToToday()
    {
        var r = P("Pflanzen gießen jede Woche");
        Assert.Equal("Pflanzen gießen", r.Title);
        Assert.Equal(7 * 86_400L, r.RepeatAfterSeconds);
        Assert.Equal(new DateTime(2026, 12, 1, 12, 0, 0), r.DueDate);
    }

    [Fact] public void Monthly() => Assert.Equal(1, P("Miete monatlich").RepeatMode);

    [Fact] public void TimeOnlyInPastMovesToTomorrow() => Assert.Equal(new DateTime(2026, 12, 2, 7, 0, 0), P("Joggen 7:00").DueDate);

    [Fact] public void CustomDefaultTime() =>
        Assert.Equal(new DateTime(2026, 12, 2, 9, 0, 0), QuickAddParser.Parse("Test morgen", Now, new TimeOnly(9, 0)).DueDate);

    [Fact] public void WordsContainingKeywordsAreKept()
    {
        var r = P("Morgenroutine planen");
        Assert.Equal("Morgenroutine planen", r.Title);
        Assert.Null(r.DueDate);
    }

    [Fact] public void OtherLanguages()
    {
        Assert.Equal(new DateTime(2026, 12, 2, 12, 0, 0), P("Llamar a Ana mañana").DueDate);
        Assert.Equal(new DateTime(2026, 12, 3, 12, 0, 0), P("Llamar pasado mañana").DueDate);
        Assert.Equal("Appeler Marie", P("Appeler Marie aujourd'hui").Title);
    }
}
