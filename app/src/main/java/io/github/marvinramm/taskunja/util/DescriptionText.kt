package io.github.marvinramm.taskunja.util

/**
 * Plain text helpers for task descriptions (no Android dependencies, so they can be unit tested).
 * Bullet points are written as "• " at the start of a line and stored as an HTML list.
 */
object DescriptionText {
    const val BULLET = "• "

    private val tag = Regex("<[^>]*>")
    private val dashAtLineStart = Regex("(?m)^- ")

    /** True when the (HTML) description contains visible text. */
    fun hasText(html: String?): Boolean {
        if (html.isNullOrBlank()) return false
        return html.replace(tag, "").replace("&nbsp;", " ").isNotBlank()
    }

    /**
     * Formats the description while typing: "- " at the start of a line becomes a bullet, Enter on a
     * bullet line starts the next bullet, and Enter on an empty bullet ends the list.
     * Returns the new text and cursor position.
     */
    fun formatInput(old: String, new: String, cursor: Int): Pair<String, Int> {
        var text = new
        var cur = cursor
        val enterTyped = new.length == old.length + 1 && cur in 1..new.length &&
            new[cur - 1] == '\n' && new.removeRange(cur - 1, cur) == old
        if (enterTyped) {
            val lineStart = new.lastIndexOf('\n', cur - 2) + 1
            val line = new.substring(lineStart, cur - 1)
            if (line.startsWith(BULLET.trim())) {
                if (line.removePrefix(BULLET.trim()).isBlank()) {
                    // Empty bullet: remove it (and the new line) – the list ends here.
                    text = new.removeRange(lineStart, cur)
                    cur = lineStart
                } else {
                    text = new.substring(0, cur) + BULLET + new.substring(cur)
                    cur += BULLET.length
                }
            }
        }
        // Same length, so the cursor stays where it is.
        text = text.replace(dashAtLineStart, BULLET)
        return text to cur
    }

    /** Plain text -> Vikunja HTML: paragraphs, line breaks and bullet lists. */
    fun toHtml(text: String): String {
        if (text.isBlank()) return ""
        return text.trim().split(Regex("\n{2,}")).joinToString("") { para ->
            val out = StringBuilder()
            val lines = mutableListOf<String>()
            val bullets = mutableListOf<String>()
            fun flushLines() {
                if (lines.isEmpty()) return
                out.append("<p>").append(lines.joinToString("<br>") { escape(it) }).append("</p>")
                lines.clear()
            }
            fun flushBullets() {
                if (bullets.isEmpty()) return
                out.append("<ul>")
                bullets.forEach { out.append("<li><p>").append(escape(it)).append("</p></li>") }
                out.append("</ul>")
                bullets.clear()
            }
            para.split("\n").forEach { line ->
                if (line.startsWith(BULLET.trim())) {
                    flushLines()
                    bullets += line.removePrefix(BULLET.trim()).trim()
                } else {
                    flushBullets()
                    lines += line
                }
            }
            flushLines()
            flushBullets()
            out.toString()
        }
    }

    private fun escape(s: String) = s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
}
