package io.github.marvinramm.taskunja.util

import java.time.DayOfWeek
import java.time.LocalDate
import java.time.LocalDateTime
import java.time.LocalTime
import java.time.temporal.TemporalAdjusters

/**
 * Parses Vikunja-style "Quick Add Magic" input in German and English.
 *
 *  - `*label` or `*"label with spaces"`  -> labels
 *  - `+project` or `+"project name"`     -> project
 *  - `!1` ... `!5`                        -> priority
 *  - dates: heute/today, morgen/tomorrow, übermorgen, Montag/monday, nächste Woche/next week,
 *    in 3 Tagen/in 3 days, 24.12., 24.12.2026, 2026-12-24, Wochenende/weekend
 *  - times: um 18 Uhr, 18:30, at 6pm
 *  - repeats: täglich/daily, jede Woche/every week, alle 3 Tage/every 3 days, monatlich/monthly
 */
object QuickAddParser {

    data class Result(
        val title: String,
        val dueDate: LocalDateTime? = null,
        val labels: List<String> = emptyList(),
        val project: String? = null,
        val priority: Int = 0,
        val repeatAfterSeconds: Long = 0,
        /** 0 = repeat_after interval, 1 = monthly */
        val repeatMode: Int = 0,
    )

    private const val DAY = 86_400L

    private val weekdays: Map<String, DayOfWeek> = mapOf(
        "montag" to DayOfWeek.MONDAY, "monday" to DayOfWeek.MONDAY,
        "dienstag" to DayOfWeek.TUESDAY, "tuesday" to DayOfWeek.TUESDAY,
        "mittwoch" to DayOfWeek.WEDNESDAY, "wednesday" to DayOfWeek.WEDNESDAY,
        "donnerstag" to DayOfWeek.THURSDAY, "thursday" to DayOfWeek.THURSDAY,
        "freitag" to DayOfWeek.FRIDAY, "friday" to DayOfWeek.FRIDAY,
        "samstag" to DayOfWeek.SATURDAY, "saturday" to DayOfWeek.SATURDAY,
        "sonntag" to DayOfWeek.SUNDAY, "sunday" to DayOfWeek.SUNDAY,
    )

    /** Unicode-aware word boundaries. */
    private const val B = "(?<![\\p{L}\\d])"
    private const val E = "(?![\\p{L}\\d])"
    private const val PREP = "(?:(?:am|an|on|bis|by|until|ab|due|fällig)\\s+)?"
    private val CI = setOf(RegexOption.IGNORE_CASE)

    private fun rx(pattern: String) = Regex(pattern, CI)

    fun parse(
        input: String,
        now: LocalDateTime = LocalDateTime.now(),
        defaultTime: LocalTime = LocalTime.of(12, 0),
    ): Result {
        var text = " $input "
        val labels = mutableListOf<String>()
        var project: String? = null
        var priority = 0
        var repeatAfter = 0L
        var repeatMode = 0
        var date: LocalDate? = null
        var time: LocalTime? = null
        val today = now.toLocalDate()

        /** Applies [regex] repeatedly; when [handler] accepts a match it is cut out of the text. */
        fun consume(regex: Regex, handler: (MatchResult) -> Boolean) {
            var start = 0
            while (start < text.length) {
                val m = regex.find(text, start) ?: return
                if (handler(m)) {
                    text = text.substring(0, m.range.first) + " " + text.substring(m.range.last + 1)
                    start = m.range.first
                } else {
                    start = m.range.last + 1
                }
            }
        }

        fun quoted(m: MatchResult) = m.groupValues[1].ifEmpty { m.groupValues[2] }.trim()

        // Labels, project, priority
        consume(Regex("(?<=\\s)\\*(?:\"([^\"]+)\"|(\\S+))")) { m -> labels += quoted(m); true }
        consume(Regex("(?<=\\s)\\+(?:\"([^\"]+)\"|(\\S+))")) { m -> project = quoted(m); true }
        consume(Regex("(?<=\\s)!([1-5])$E")) { m -> priority = m.groupValues[1].toInt(); true }

        // Repeats
        consume(rx("$B(?:alle|every)\\s+(\\d+)\\s+(tage|days|wochen|weeks|monate|months|stunden|hours)$E")) { m ->
            val n = m.groupValues[1].toLong()
            repeatAfter = when (m.groupValues[2].lowercase()) {
                "tage", "days" -> n * DAY
                "wochen", "weeks" -> n * 7 * DAY
                "monate", "months" -> n * 30 * DAY
                else -> n * 3600
            }
            true
        }
        consume(rx("$B(?:täglich|daily|jeden\\s+tag|every\\s+day)$E")) { repeatAfter = DAY; true }
        consume(rx("$B(?:wöchentlich|weekly|jede\\s+woche|every\\s+week)$E")) { repeatAfter = 7 * DAY; true }
        consume(rx("$B(?:monatlich|monthly|jeden\\s+monat|every\\s+month)$E")) { repeatMode = 1; repeatAfter = 0; true }
        consume(rx("$B(?:jährlich|yearly|annually|jedes\\s+jahr|every\\s+year)$E")) { repeatAfter = 365 * DAY; true }

        // Explicit dates
        consume(rx("$B$PREP(\\d{4})-(\\d{1,2})-(\\d{1,2})$E")) { m ->
            val parsed = runCatching {
                LocalDate.of(m.groupValues[1].toInt(), m.groupValues[2].toInt(), m.groupValues[3].toInt())
            }.getOrNull()
            if (parsed != null) date = parsed
            parsed != null
        }
        consume(rx("$B$PREP(\\d{1,2})\\.(\\d{1,2})\\.(\\d{2,4})?(?!\\d)")) { m ->
            val d = m.groupValues[1].toInt()
            val mo = m.groupValues[2].toInt()
            val yRaw = m.groupValues[3]
            val y = if (yRaw.isEmpty()) today.year else yRaw.toInt().let { if (it < 100) 2000 + it else it }
            var parsed = runCatching { LocalDate.of(y, mo, d) }.getOrNull()
            if (parsed != null && yRaw.isEmpty() && parsed.isBefore(today)) parsed = parsed.plusYears(1)
            if (parsed != null) date = parsed
            parsed != null
        }

        // Relative dates (order matters: übermorgen before morgen)
        consume(rx("$B${PREP}in\\s+(\\d+)\\s+(tagen|tag|days?|wochen|woche|weeks?|monaten|monat|months?)$E")) { m ->
            val n = m.groupValues[1].toLong()
            date = when (m.groupValues[2].lowercase().first()) {
                't', 'd' -> today.plusDays(n)
                'w' -> today.plusWeeks(n)
                else -> today.plusMonths(n)
            }
            true
        }
        consume(rx("$B(?:übermorgen|day\\s+after\\s+tomorrow|pasado\\s+mañana|après-demain|dopodomani|overmorgen|depois\\s+de\\s+amanhã|pojutrze)$E")) {
            date = today.plusDays(2); true
        }
        consume(rx("$B(?:heute\\s+abend|tonight)$E")) {
            date = today
            if (time == null) time = LocalTime.of(19, 0)
            true
        }
        consume(rx("$B(?:heute|today|hoy|aujourd['’]hui|oggi|vandaag|hoje|dzisiaj|dziś)$E")) { date = today; true }
        consume(rx("$B(?:morgen|tomorrow|mañana|demain|domani|amanhã|jutro)$E")) { date = today.plusDays(1); true }
        consume(rx("$B(?:nächste\\s+woche|next\\s+week)$E")) { date = today.plusWeeks(1); true }
        consume(rx("$B(?:nächsten\\s+monat|next\\s+month)$E")) { date = today.plusMonths(1); true }
        consume(rx("$B(?:(?:dieses|am)\\s+)?(?:wochenende|this\\s+weekend|weekend)$E")) {
            date = today.with(TemporalAdjusters.nextOrSame(DayOfWeek.SATURDAY)); true
        }
        val weekdayAlt = weekdays.keys.joinToString("|")
        consume(rx("$B$PREP(?:(?:nächsten|nächster|kommenden|next|this)\\s+)?($weekdayAlt)$E")) { m ->
            val dow = weekdays.getValue(m.groupValues[1].lowercase())
            date = today.with(TemporalAdjusters.next(dow)); true
        }

        // Times
        consume(rx("$B(?:(?:um|at)\\s+)?(\\d{1,2})(?::(\\d{2}))?\\s*(am|pm)$E")) { m ->
            var h = m.groupValues[1].toInt()
            val min = m.groupValues[2].toIntOrNull() ?: 0
            if (h > 12 || min > 59) return@consume false
            if (h == 12) h = 0
            if (m.groupValues[3].equals("pm", true)) h += 12
            time = LocalTime.of(h, min); true
        }
        consume(rx("$B(?:(?:um|at)\\s+)?(\\d{1,2}):(\\d{2})(?:\\s*uhr)?$E")) { m ->
            val h = m.groupValues[1].toInt(); val min = m.groupValues[2].toInt()
            if (h > 23 || min > 59) return@consume false
            time = LocalTime.of(h, min); true
        }
        consume(rx("$B(?:um\\s+)?(\\d{1,2})\\s*uhr$E")) { m ->
            val h = m.groupValues[1].toInt()
            if (h > 23) return@consume false
            time = LocalTime.of(h, 0); true
        }
        consume(rx("$B(?:um|at)\\s+(\\d{1,2})$E")) { m ->
            val h = m.groupValues[1].toInt()
            if (h > 23) return@consume false
            time = LocalTime.of(h, 0); true
        }

        if (date == null && (repeatAfter > 0 || repeatMode == 1)) date = today
        val t = time
        if (date == null && t != null) {
            date = if (t.isAfter(now.toLocalTime())) today else today.plusDays(1)
        }
        val due = date?.atTime(time ?: defaultTime)

        return Result(
            title = text.replace(Regex("\\s+"), " ").trim(),
            dueDate = due,
            labels = labels.distinct(),
            project = project,
            priority = priority,
            repeatAfterSeconds = repeatAfter,
            repeatMode = repeatMode,
        )
    }
}
