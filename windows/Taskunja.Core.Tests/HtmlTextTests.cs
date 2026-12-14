using Taskunja.Core.Logic;

namespace Taskunja.Core.Tests;

public class HtmlTextTests
{
    [Fact] public void DashBecomesBullet()
    {
        Assert.Equal(("• ", 2), HtmlText.FormatInput("-", "- ", 2));
        Assert.Equal(("Shopping\n• ", 11), HtmlText.FormatInput("Shopping\n-", "Shopping\n- ", 11));
        Assert.Equal(("a - b", 4), HtmlText.FormatInput("a -", "a - b", 4));
    }

    [Fact] public void EnterContinuesList()
    {
        Assert.Equal(("• Milk\n• ", 9), HtmlText.FormatInput("• Milk", "• Milk\n", 7));
        Assert.Equal(("• Mi\n• lk", 7), HtmlText.FormatInput("• Milk", "• Mi\nlk", 5));
        Assert.Equal(("Milk\n", 5), HtmlText.FormatInput("Milk", "Milk\n", 5));
    }

    [Fact] public void EnterOnEmptyBulletEndsList() =>
        Assert.Equal(("• Milk\n", 7), HtmlText.FormatInput("• Milk\n• ", "• Milk\n• \n", 10));

    [Fact] public void BulletsBecomeHtmlList()
    {
        Assert.Equal("<p>Buy</p><ul><li><p>Milk</p></li><li><p>Eggs &amp; ham</p></li></ul><p>Done</p>",
            HtmlText.FromPlain("Buy\r• Milk\r• Eggs & ham\rDone"));
        Assert.Equal("<p>a<br>b</p><p>c</p>", HtmlText.FromPlain("a\nb\n\nc"));
    }

    [Fact] public void ListRoundTrip()
    {
        var html = HtmlText.FromPlain("Buy\n• Milk\n• Eggs");
        Assert.Equal("Buy\n\n• Milk\n• Eggs", HtmlText.ToPlain(html));
        Assert.Equal(html, HtmlText.FromPlain(HtmlText.ToPlain(html)));
    }

    [Fact] public void HasText()
    {
        Assert.True(HtmlText.HasText("<p>Hi</p>"));
        Assert.False(HtmlText.HasText("<p></p>"));
        Assert.False(HtmlText.HasText("<p>&nbsp;</p>"));
        Assert.False(HtmlText.HasText(null));
    }
}
