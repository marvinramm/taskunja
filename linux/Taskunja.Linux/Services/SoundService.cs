using System.Diagnostics;

namespace Taskunja.App.Services;

/// <summary>Short sound when a task is ticked off, played by the sound system's own command line player.</summary>
public sealed class SoundService(AppServices app)
{
    /// <summary>Available sounds; the names are also the keys of their labels ("tone_" + name).</summary>
    public static readonly string[] Tones = ["chime", "pop", "bell", "success"];

    // PipeWire, PulseAudio, ALSA – whichever is installed
    private static readonly string[] Players = ["pw-play", "paplay", "aplay"];
    private static string? _player;

    /// <summary>A task was completed: plays the chosen sound if enabled in the settings.</summary>
    public void TaskDone()
    {
        var s = app.Settings.Current;
        if (s.DoneSound) Play(s.DoneTone);
    }

    /// <summary>Plays one of the <see cref="Tones"/> (also used as preview in the settings).</summary>
    public void Play(string tone)
    {
        if (!Tones.Contains(tone)) tone = Tones[0];
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds", $"done_{tone}.wav");
        _player ??= Players.FirstOrDefault(InPath) ?? "";
        if (_player.Length == 0 || !File.Exists(path)) return;
        try
        {
            var p = Process.Start(new ProcessStartInfo(_player) { ArgumentList = { path }, RedirectStandardError = true, RedirectStandardOutput = true });
            if (p is null) return;
            p.EnableRaisingEvents = true;
            p.Exited += (_, _) => p.Dispose();
        }
        catch (Exception) { /* no audio device etc. – completing the task matters more */ }
    }

    private static bool InPath(string name) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries).Any(d => File.Exists(Path.Combine(d, name)));
}
