using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Taskunja.App.Services;

namespace Taskunja.Linux.Tests;

public partial class ServiceTests
{
    [GeneratedRegex(@"\{(\d)\}")] private static partial Regex Placeholder();

    private static string TempDir() => Directory.CreateTempSubdirectory("taskunja-test").FullName;

    [Fact]
    public void Every_language_has_all_texts_and_placeholders()
    {
        var english = L.Load("en-US");
        Assert.True(english.Count > 200);
        foreach (var tag in L.Supported)
        {
            var texts = L.Load(tag);
            Assert.Equal(english.Keys.Order(), texts.Keys.Order());
            foreach (var (key, text) in texts)
            {
                static string[] Args(string s) => Placeholder().Matches(s).Select(m => m.Value).Distinct().Order().ToArray();
                Assert.False(string.IsNullOrWhiteSpace(text), $"{tag}/{key}");
                if (!key.EndsWith("_one")) Assert.True(Args(english[key]).SequenceEqual(Args(text)), $"{tag}/{key}: {text}");
            }
        }
    }

    [Fact]
    public void Session_is_encrypted_and_only_readable_with_the_key()
    {
        var dir = TempDir();
        var secret = new SecretProtector(dir, useKeyring: false).Protect("my token");
        Assert.DoesNotContain("my token", secret);
        Assert.Equal("my token", new SecretProtector(dir, useKeyring: false).Unprotect(secret));
        Assert.Null(new SecretProtector(TempDir(), useKeyring: false).Unprotect(secret));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(dir, "session.key")));
    }

    [Fact]
    public async Task Second_start_hands_its_command_to_the_first()
    {
        var dir = TempDir();
        var received = new TaskCompletionSource<string>();
        var first = SingleInstance.Acquire("t", "show", dir);
        Assert.NotNull(first);
        first.Listen(received.SetResult);
        Assert.Null(SingleInstance.Acquire("t", "quick-add", dir));
        Assert.Equal("quick-add", await received.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        first.Dispose();
        using var next = SingleInstance.Acquire("t", "show", dir);
        Assert.NotNull(next);
    }

    [Fact]
    public void Update_picks_the_AppImage_of_this_architecture()
    {
        const string json = """
            {"tag_name":"v1.2.3","assets":[
              {"name":"Taskunja-v1.2.3.apk","browser_download_url":"https://github.com/x/a.apk","digest":"sha256:00"},
              {"name":"Taskunja-v1.2.3-x86_64.AppImage","browser_download_url":"https://github.com/x/x64","digest":"sha256:AB"},
              {"name":"Taskunja-v1.2.3-aarch64.AppImage","browser_download_url":"https://evil.example/arm","digest":"sha256:CD"}]}
            """;
        var x64 = UpdateService.Parse(json, Architecture.X64);
        Assert.Equal((new Version(1, 2, 3, 0), "https://github.com/x/x64", "ab"), (x64.Version, x64.Url, x64.Sha256));
        Assert.Null(UpdateService.Parse(json, Architecture.Arm64).Url);
        Assert.True(UpdateService.ParseVersion("v0.10.0") > UpdateService.ParseVersion("v0.9.9"));
    }

    [Theory]
    [InlineData("GNOME", null, null, true)]
    [InlineData("ubuntu:GNOME", null, "24", true)]
    [InlineData("GNOME", "Adwaita", "24", false)] // the environment wins over the settings
    [InlineData("KDE", null, null, false)]
    [InlineData(null, null, null, false)]
    public void Only_GNOME_is_asked_for_the_cursor(string? desktop, string? theme, string? size, bool expected) =>
        Assert.Equal(expected, CursorSetup.NeedsSettings(desktop, theme, size));

    [Fact]
    public void Start_waits_for_the_cursor_settings_of_the_desktop()
    {
        var answers = new Queue<string?>(["", "Xft.dpi:\t192\n", "Xft.dpi:\t192\nXcursor.size:\t48\nXcursor.theme:\tAdwaita\n"]);
        Assert.True(CursorSetup.WaitForSettings(answers.Dequeue, TimeSpan.FromSeconds(10), TimeSpan.Zero));
        Assert.Empty(answers);
        Assert.False(CursorSetup.WaitForSettings(() => "", TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(5)));
        Assert.False(CursorSetup.WaitForSettings(() => null, TimeSpan.FromMinutes(1), TimeSpan.Zero)); // no display
    }

    [Fact]
    public void Autostart_entry_is_written_and_removed()
    {
        Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", TempDir());
        Autostart.Set(true);
        Assert.True(Autostart.IsEnabled);
        Autostart.Set(false);
        Assert.False(Autostart.IsEnabled);
        Assert.Equal("\"/home/me/My Apps/100%%.AppImage\"", Autostart.Quote("/home/me/My Apps/100%.AppImage"));
    }

    [Fact]
    public void Notification_text_is_escaped() => Assert.Equal("a &lt;b&gt; &amp;amp;", Notifier.Escape("a <b> &amp;"));
}
