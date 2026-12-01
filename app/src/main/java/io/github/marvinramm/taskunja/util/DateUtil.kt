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

    /** Human friendly relative label, e.g. "Heute 18:00", "Morgen", "Mo., 3. Dez.". */
    fun friendly(millis: Long, locale: Locale = Locale.getDefault()): String {
        val dt = toLocalDateTime(millis)
        val today = LocalDate.now()
        val days = ChronoUnit.DAYS.between(today, dt.toLocalDate())
        val de = locale.language == "de"
        val dayLabel = when (days) {
            0L -> if (de) "Heute" else "Today"
            1L -> if (de) "Morgen" else "Tomorrow"
            -1L -> if (de) "Gestern" else "Yesterday"
            in 2L..6L -> dt.format(DateTimeFormatter.ofPattern("EEEE", locale))
            else -> if (dt.year == today.year) dt.format(DateTimeFormatter.ofPattern(if (de) "EE, d. MMM" else "EE, MMM d", locale))
            else dt.format(DateTimeFormatter.ofLocalizedDate(FormatStyle.MEDIUM).withLocale(locale))
        }
        return if (hasTime(millis)) "$dayLabel ${dt.format(DateTimeFormatter.ofPattern("HH:mm"))}" else dayLabel
    }

    fun time(millis: Long): String = toLocalDateTime(millis).format(DateTimeFormatter.ofPattern("HH:mm"))

    fun dayHeader(date: LocalDate, locale: Locale = Locale.getDefault()): String {
        val today = LocalDate.now()
        val de = locale.language == "de"
        val base = date.format(DateTimeFormatter.ofPattern(if (de) "EEEE, d. MMMM" else "EEEE, MMMM d", locale))
        return when (ChronoUnit.DAYS.between(today, date)) {
            0L -> (if (de) "Heute · " else "Today · ") + base
            1L -> (if (de) "Morgen · " else "Tomorrow · ") + base
            else -> base
        }
    }
}
