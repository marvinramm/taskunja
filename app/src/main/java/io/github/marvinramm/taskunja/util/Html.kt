package io.github.marvinramm.taskunja.util

import android.text.Html

/** Vikunja stores task descriptions as HTML (from its rich text editor). */
object HtmlText {
    fun toPlain(html: String?): String {
        if (html.isNullOrBlank()) return ""
        if (!html.contains('<')) return html
        val prepared = html
            .replace(Regex("(?i)<li[^>]*>"), "<br>• ")
            .replace(Regex("(?i)<input[^>]*checked[^>]*>"), "☑ ")
            .replace(Regex("(?i)<input[^>]*>"), "☐ ")
        return Html.fromHtml(prepared, Html.FROM_HTML_MODE_COMPACT).toString().trim()
    }

    fun fromPlain(text: String): String {
        if (text.isBlank()) return ""
        return text.trim().split(Regex("\n{2,}")).joinToString("") { para ->
            "<p>" + para.split("\n").joinToString("<br>") { escape(it) } + "</p>"
        }
    }

    private fun escape(s: String) = s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
}
