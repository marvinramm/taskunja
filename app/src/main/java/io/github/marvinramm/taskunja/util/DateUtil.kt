package io.github.marvinramm.taskunja.util

import java.time.Instant
import java.time.LocalDate
import java.time.LocalDateTime
import java.time.LocalTime
import java.time.OffsetDateTime
import java.time.ZoneId
import java.time.ZonedDateTime
import java.time.format.DateTimeFormatter
import java.time.format.FormatStyle
import java.time.temporal.ChronoUnit
import java.util.Locale

object DateUtil {
    /** Vikunja uses the Go zero time to express "no date". */
    const val NULL_DATE = "0001-01-01T00:00:00Z"

    fun parse(value: String?): Long? {
        if (value.isNullOrBlank() || value.startsWith("0001-01-01")) return null
        return try {
            OffsetDateTime.parse(value).toInstant().toEpochMilli()
        } catch (e: Exception) {
            try {
                Instant.parse(value).toEpochMilli()
            } catch (e2: Exception) {
                null
            }
        }
    }

    fun format(millis: Long?): String? =
        millis?.let { Instant.ofEpochMilli(it).atZone(ZoneId.systemDefault()).toOffsetDateTime().format(DateTimeFormatter.ISO_OFFSET_DATE_TIME) }

    fun zone(): ZoneId = ZoneId.systemDefault()

    fun toLocalDate(millis: Long): LocalDate = Instant.ofEpochMilli(millis).atZone(zone()).toLocalDate()

    fun toLocalDateTime(millis: Long): LocalDateTime = Instant.ofEpochMilli(millis).atZone(zone()).toLocalDateTime()

    fun toMillis(date: LocalDate, time: LocalTime = LocalTime.of(12, 0)): Long =
        ZonedDateTime.of(date, time, zone()).toInstant().toEpochMilli()

    fun startOfDay(date: LocalDate = LocalDate.now()): Long = date.atStartOfDay(zone()).toInstant().toEpochMilli()

    fun endOfDay(date: LocalDate = LocalDate.now()): Long = startOfDay(date.plusDays(1)) - 1

    fun isOverdue(millis: Long?): Boolean = millis != null && millis < System.currentTimeMillis()

    /** True if the time component is meaningful (not exactly midnight / end of day). */
    fun hasTime(millis: Long): Boolean {
        val t = toLocalDateTime(millis).toLocalTime()
        return !(t == LocalTime.MIDNIGHT || (t.hour == 23 && t.minute == 59))
    }

    /** "today" / "tomorrow" / "yesterday" in the given language (ICU, works for every locale). */
    private fun relativeDay(days: Long, locale: Locale): String? {
        val direction = when (days) {
            0L -> android.icu.text.RelativeDateTimeFormatter.Direction.THIS
            1L -> android.icu.text.RelativeDateTimeFormatter.Direction.NEXT
            -1L -> android.icu.text.RelativeDateTimeFormatter.Direction.LAST
            else -> return null
        }
        val text = android.icu.text.RelativeDateTimeFormatter.getInstance(android.icu.util.ULocale.forLocale(locale))
            .format(direction, android.icu.text.RelativeDateTimeFormatter.AbsoluteUnit.DAY)
        return text.replaceFirstChar { if (it.isLowerCase()) it.titlecase(locale) else it.toString() }
    }

    /** Localized pattern for a skeleton such as "EEEMMMd" (order and punctuation per language). */
    private fun pattern(skeleton: String, locale: Locale): DateTimeFormatter =
        DateTimeFormatter.ofPattern(android.text.format.DateFormat.getBestDateTimePattern(locale, skeleton), locale)

    /** Human friendly relative label, e.g. "Today 18:00", "Tomorrow", "Mon, Dec 3" – localized. */
    fun friendly(millis: Long, locale: Locale = Locale.getDefault()): String {
        val dt = toLocalDateTime(millis)
        val today = LocalDate.now()
        val days = ChronoUnit.DAYS.between(today, dt.toLocalDate())
        val dayLabel = relativeDay(days, locale) ?: when (days) {
            in 2L..6L -> dt.format(pattern("EEEE", locale))
            else -> if (dt.year == today.year) dt.format(pattern("EEEMMMd", locale))
            else dt.format(DateTimeFormatter.ofLocalizedDate(FormatStyle.MEDIUM).withLocale(locale))
        }
        return if (hasTime(millis)) "$dayLabel ${time(millis, locale)}" else dayLabel
    }

    fun time(millis: Long, locale: Locale = Locale.getDefault()): String =
        toLocalDateTime(millis).format(DateTimeFormatter.ofLocalizedTime(FormatStyle.SHORT).withLocale(locale))

    fun dayHeader(date: LocalDate, locale: Locale = Locale.getDefault()): String {
        val base = date.format(pattern("EEEEMMMMd", locale))
        val rel = relativeDay(ChronoUnit.DAYS.between(LocalDate.now(), date), locale)
        return if (rel != null && rel != base) "$rel · $base" else base
    }
}
