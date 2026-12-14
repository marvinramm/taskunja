using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Taskunja.Core.Logic;

/// <summary>Vikunja stores descriptions and comments as HTML from its rich text editor.</summary>
public static partial class HtmlText
{
    [GeneratedRegex(@"<\s*br\s*/?>", RegexOptions.IgnoreCase)] private static partial Regex LineBreakRx();
    [GeneratedRegex(@"</p>|</div>|</h\d>|</ul>|</ol>", RegexOptions.IgnoreCase)] private static partial Regex ParagraphRx();
    [GeneratedRegex(@"<li[^>]*>\s*(<p[^>]*>)?", RegexOptions.IgnoreCase)] private static partial Regex ListItemRx();
    [GeneratedRegex(@"(</p>\s*)?</li>", RegexOptions.IgnoreCase)] private static partial Regex ListItemEndRx();
    [GeneratedRegex(@"(?m)^- ")] private static partial Regex DashAtLineStartRx();
    [GeneratedRegex(@"\n{2,}")] private static partial Regex BlankLineRx();

    /// <summary>Bullet at the start of a description line.</summary>
    public const string Bullet = "• ";
    [GeneratedRegex(@"<input[^>]*checked[^>]*>", RegexOptions.IgnoreCase)] private static partial Regex CheckedRx();
    [GeneratedRegex(@"<input[^>]*>", RegexOptions.IgnoreCase)] private static partial Regex UncheckedRx();
    [GeneratedRegex(@"<[^>]+>")] private static partial Regex TagRx();
    [GeneratedRegex(@"\n{3,}")] private static partial Regex ManyBreaksRx();

    public static string ToPlain(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        if (!html.Contains('<')) return html;
        // Vikunja's editor wraps list items in <p>; keep bullet and text on one line.
        var s = ListItemEndRx().Replace(html, "");
        s = ListItemRx().Replace(s, "\n• ");
        s = CheckedRx().Replace(s, "☑ ");
        s = UncheckedRx().Replace(s, "☐ ");
        s = LineBreakRx().Replace(s, "\n");
        s = ParagraphRx().Replace(s, "\n\n");
        s = TagRx().Replace(s, "");
        s = WebUtility.HtmlDecode(s);
        return ManyBreaksRx().Replace(s, "\n\n").Trim();
    }

    /// <summary>True when the (HTML) description contains visible text.</summary>
    public static bool HasText(string? html) =>
        !string.IsNullOrWhiteSpace(html) && !string.IsNullOrWhiteSpace(TagRx().Replace(html, "").Replace("&nbsp;", " "));

    /// <summary>Plain text (with "• " bullet lines) -> HTML: paragraphs, line breaks and bullet lists.</summary>
    public static string FromPlain(string text)
    {
        text = Normalize(text);
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder();
        foreach (var para in BlankLineRx().Split(text.Trim()))
        {
            var lines = new List<string>();
            var bullets = new List<string>();
            void FlushLines()
            {
                if (lines.Count == 0) return;
                sb.Append("<p>").Append(string.Join("<br>", lines.Select(WebUtility.HtmlEncode))).Append("</p>");
                lines.Clear();
            }
            void FlushBullets()
            {
                if (bullets.Count == 0) return;
                sb.Append("<ul>");
                foreach (var b in bullets) sb.Append("<li><p>").Append(WebUtility.HtmlEncode(b)).Append("</p></li>");
                sb.Append("</ul>");
                bullets.Clear();
            }
            foreach (var line in para.Split('\n'))
            {
                if (line.StartsWith('•')) { FlushLines(); bullets.Add(line[1..].Trim()); }
                else { FlushBullets(); lines.Add(line); }
            }
            FlushLines();
            FlushBullets();
        }
        return sb.ToString();
    }

    /// <summary>Line breaks as "\n" (WinUI text boxes use "\r").</summary>
    public static string Normalize(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    /// <summary>
    /// Formats the description while typing: "- " at the start of a line becomes a bullet, Enter on a bullet
    /// line starts the next bullet, Enter on an empty bullet ends the list. Returns text and cursor position.
    /// </summary>
    public static (string Text, int Cursor) FormatInput(string old, string text, int cursor)
    {
        var cur = cursor;
        var enterTyped = text.Length == old.Length + 1 && cur >= 1 && cur <= text.Length &&
            text[cur - 1] == '\n' && text.Remove(cur - 1, 1) == old;
        if (enterTyped)
        {
            var lineStart = cur >= 2 ? text.LastIndexOf('\n', cur - 2) + 1 : 0;
            var line = text[lineStart..(cur - 1)];
            if (line.StartsWith('•'))
            {
                if (string.IsNullOrWhiteSpace(line[1..]))
                {
                    text = text.Remove(lineStart, cur - lineStart); // empty bullet: the list ends here
                    cur = lineStart;
                }
                else
                {
                    text = text.Insert(cur, Bullet);
                    cur += Bullet.Length;
                }
            }
        }
        // Same length, so the cursor stays where it is.
        return (DashAtLineStartRx().Replace(text, Bullet), cur);
    }
}
