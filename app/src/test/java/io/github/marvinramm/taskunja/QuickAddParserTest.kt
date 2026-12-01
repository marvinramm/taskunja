package io.github.marvinramm.taskunja

import io.github.marvinramm.taskunja.util.QuickAddParser
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test
import java.time.LocalDateTime
import java.time.LocalTime

class QuickAddParserTest {
    // Tuesday, 1 Dec 2026, 10:00
    private val now = LocalDateTime.of(2026, 12, 1, 10, 0)

    private fun p(s: String) = QuickAddParser.parse(s, now)

    @Test fun plainTitle() {
        val r = p("Milch kaufen")
        assertEquals("Milch kaufen", r.title)
        assertNull(r.dueDate)
    }

    @Test fun labelsProjectPriority() {
        val r = p("Einkaufen *haushalt *\"wichtig dringend\" +Privat !3")
        assertEquals("Einkaufen", r.title)
        assertEquals(listOf("haushalt", "wichtig dringend"), r.labels)
        assertEquals("Privat", r.project)
        assertEquals(3, r.priority)
    }

    @Test fun tomorrowWithTime() {
        val r = p("Arzt anrufen morgen um 18 Uhr")
        assertEquals("Arzt anrufen", r.title)
        assertEquals(LocalDateTime.of(2026, 12, 2, 18, 0), r.dueDate)
    }

    @Test fun uebermorgenNotMorgen() {
        val r = p("Paket abholen übermorgen")
        assertEquals("Paket abholen", r.title)
        assertEquals(LocalDateTime.of(2026, 12, 3, 12, 0), r.dueDate)
    }

    @Test fun englishWeekdayAndPm() {
        val r = p("Call Bob on friday at 6pm")
        assertEquals("Call Bob", r.title)
        assertEquals(LocalDateTime.of(2026, 12, 4, 18, 0), r.dueDate)
    }

    @Test fun germanDate() {
        val r = p("Geschenke 24.12. 9:30")
        assertEquals("Geschenke", r.title)
        assertEquals(LocalDateTime.of(2026, 12, 24, 9, 30), r.dueDate)
    }

    @Test fun pastDateRollsToNextYear() {
        val r = p("Steuer 15.03.")
        assertEquals(LocalDateTime.of(2027, 3, 15, 12, 0), r.dueDate)
    }

    @Test fun isoDate() {
        val r = p("Release 2027-01-05")
        assertEquals("Release", r.title)
        assertEquals(LocalDateTime.of(2027, 1, 5, 12, 0), r.dueDate)
    }

    @Test fun inDays() {
        val r = p("Report in 3 Tagen")
        assertEquals("Report", r.title)
        assertEquals(LocalDateTime.of(2026, 12, 4, 12, 0), r.dueDate)
    }

    @Test fun repeatingDefaultsToToday() {
        val r = p("Pflanzen gießen jede Woche")
        assertEquals("Pflanzen gießen", r.title)
        assertEquals(7 * 86_400L, r.repeatAfterSeconds)
        assertEquals(LocalDateTime.of(2026, 12, 1, 12, 0), r.dueDate)
    }

    @Test fun repeatEveryNDays() {
        val r = p("Filter wechseln alle 3 Tage")
        assertEquals(3 * 86_400L, r.repeatAfterSeconds)
    }

    @Test fun monthly() {
        val r = p("Miete monatlich")
        assertEquals("Miete", r.title)
        assertEquals(1, r.repeatMode)
    }

    @Test fun timeOnlyInPastMovesToTomorrow() {
        val r = p("Joggen 7:00")
        assertEquals(LocalDateTime.of(2026, 12, 2, 7, 0), r.dueDate)
    }

    @Test fun customDefaultTime() {
        val r = QuickAddParser.parse("Test morgen", now, LocalTime.of(9, 0))
        assertEquals(LocalDateTime.of(2026, 12, 2, 9, 0), r.dueDate)
    }

    @Test fun otherLanguagesTodayTomorrow() {
        assertEquals(LocalDateTime.of(2026, 12, 2, 12, 0), p("Llamar a Ana mañana").dueDate)
        assertEquals(LocalDateTime.of(2026, 12, 3, 12, 0), p("Llamar pasado mañana").dueDate)
        assertEquals(LocalDateTime.of(2026, 12, 1, 12, 0), p("Appeler Marie aujourd'hui").dueDate)
        assertEquals("Appeler Marie", p("Appeler Marie aujourd'hui").title)
        assertEquals(LocalDateTime.of(2026, 12, 2, 12, 0), p("Chiamare domani").dueDate)
    }

    @Test fun wordsContainingKeywordsAreKept() {
        val r = p("Morgenroutine planen")
        assertEquals("Morgenroutine planen", r.title)
        assertNull(r.dueDate)
    }
}
