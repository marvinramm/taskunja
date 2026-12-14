package io.github.marvinramm.taskunja.util

import android.text.Html

/** Vikunja stores task descriptions as HTML (from its rich text editor). */
object HtmlText {
    fun toPlain(html: String?): String {
        if (html.isNullOrBlank()) return ""
        if (!html.contains('<')) return html
        val prepared = html
            // Vikunja's editor wraps list items in <p>; keep bullet and text on one line.
            .replace(Regex("(?i)<li[^>]*>\\s*(<p[^>]*>)?"), "<br>• ")
            .replace(Regex("(?i)(</p>\\s*)?</li>"), "")
            .replace(Regex("(?i)(<[uo]l[^>]*>)\\s*<br>"), "$1")
            .replace(Regex("(?i)<input[^>]*checked[^>]*>"), "☑ ")
            .replace(Regex("(?i)<input[^>]*>"), "☐ ")
        return Html.fromHtml(prepared, Html.FROM_HTML_MODE_COMPACT).toString().trim()
    }

    /** Plain text (with "• " bullet lines) -> HTML. */
    fun fromPlain(text: String): String = DescriptionText.toHtml(text)
}
