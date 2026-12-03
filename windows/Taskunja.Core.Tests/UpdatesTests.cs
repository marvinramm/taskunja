using Taskunja.Core.Logic;

namespace Taskunja.Core.Tests;

public class UpdatesTests
{
    [Theory]
    [InlineData("0.6.0", "0.5.0", true)]
    [InlineData("v0.5.1", "0.5.0", true)]
    [InlineData("0.10.0", "0.9.9", true)]
    [InlineData("1.0", "0.9.9", true)]
    [InlineData("0.5.0", "0.5.0", false)]
    [InlineData("0.4.9", "0.5.0", false)]
    [InlineData("0.5.0", "0.5.0-debug", false)]
    public void ComparesVersions(string candidate, string current, bool newer) =>
        Assert.Equal(newer, Updates.IsNewer(candidate, current));

    private const string Release = """
        {"tag_name":"v0.6.0","assets":[
          {"name":"Taskunja-v0.6.0.apk","size":10,"browser_download_url":"https://x/apk"},
          {"name":"Taskunja-Setup-arm64-v0.6.0.exe","size":20,"browser_download_url":"https://x/arm"},
          {"name":"Taskunja-Setup-x64-v0.6.0.exe","size":30,"browser_download_url":"https://x/x64"}]}
        """;

    [Fact] public void PicksSetupForArchitecture()
    {
        Assert.Equal(new AppRelease("0.6.0", "https://x/x64", 30), Updates.ParseWindowsRelease(Release, "x64"));
        Assert.Equal(new AppRelease("0.6.0", "https://x/arm", 20), Updates.ParseWindowsRelease(Release, "arm64"));
    }

    [Fact] public void NoInstallerMeansNoUpdate() =>
        Assert.Null(Updates.ParseWindowsRelease("""{"tag_name":"v0.3.0","assets":[{"name":"Taskunja-v0.3.0.apk"}]}""", "x64"));
}
