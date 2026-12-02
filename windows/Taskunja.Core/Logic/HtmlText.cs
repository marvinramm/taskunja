using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Taskunja.Core.Logic;

/// <summary>Vikunja stores descriptions and comments as HTML from its rich text editor.</summary>
public static partial class HtmlText
{
    [GeneratedRegex(@"<\s*br\s*/?>", RegexOptions.IgnoreCase)] private static partial Regex LineBreakRx();
    [GeneratedRegex(@"</p>|</div>|</h\d>|</ul>|</ol>", RegexOptions.IgnoreCase)] private static partial Regex ParagraphRx();
    [GeneratedRegex(@"<li[^>]*>", RegexOptions.IgnoreCase)] private static partial Regex ListItemRx();
    [GeneratedRegex(@"<input[^>]*checked[^>]*>", RegexOptions.IgnoreCase)] private static partial Regex CheckedRx();
    [GeneratedRegex(@"<input[^>]*>", RegexOptions.IgnoreCase)] private static partial Regex UncheckedRx();
    [GeneratedRegex(@"<[^>]+>")] private static partial Regex TagRx();
    [GeneratedRegex(@"\n{3,}")] private static partial Regex ManyBreaksRx();

    public static string ToPlain(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        if (!html.Contains('<')) return html;
        var s = ListItemRx().Replace(html, "\n• ");
        s = CheckedRx().Replace(s, "☑ ");
        s = UncheckedRx().Replace(s, "☐ ");
        s = LineBreakRx().Replace(s, "\n");
        s = ParagraphRx().Replace(s, "\n\n");
        s = TagRx().Replace(s, "");
        s = WebUtility.HtmlDecode(s);
        return ManyBreaksRx().Replace(s, "\n\n").Trim();
    }

    public static string FromPlain(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder();
        foreach (var para in text.Trim().Replace("\r\n", "\n").Split("\n\n"))
            sb.Append("<p>").Append(string.Join("<br>", para.Split('\n').Select(WebUtility.HtmlEncode))).Append("</p>");
        return sb.ToString();
    }
}
