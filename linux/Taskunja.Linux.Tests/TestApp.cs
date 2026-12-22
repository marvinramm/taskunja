using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Headless;
using Taskunja.App;

[assembly: SupportedOSPlatform("linux")]
[assembly: AvaloniaTestApplication(typeof(Taskunja.Linux.Tests.TestApp))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Taskunja.Linux.Tests;

public static class TestApp
{
    public static readonly string Dir = Directory.CreateTempSubdirectory("taskunja-tests").FullName;

    /// <summary>The real app with the sample data of --demo in a temporary folder.</summary>
    public static AppBuilder BuildAvaloniaApp()
    {
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", Dir);
        Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", Path.Combine(Dir, "config"));
        Program.Demo = true;
        Program.Options["lang"] = "en-US";
        return AppBuilder.Configure<Taskunja.App.App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}
