using System.Net.Sockets;
using System.Text;

namespace Taskunja.App.Services;

/// <summary>
/// One running Taskunja per user: the first start holds a lock file and listens on a Unix socket,
/// later starts send their command ("show", "quick-add", "quit") there and end.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly FileStream _lock;
    private readonly string _socketPath;
    private Socket? _listener;

    private SingleInstance(FileStream lockFile, string socketPath)
    {
        _lock = lockFile;
        _socketPath = socketPath;
    }

    private static string RuntimeDir()
    {
        if (Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } dir && Directory.Exists(dir)) return dir;
        LinuxPaths.CreatePrivateDirectory(LinuxPaths.DataDir);
        return LinuxPaths.DataDir;
    }

    /// <returns>null when another instance is running; it has received <paramref name="command"/>.</returns>
    public static SingleInstance? Acquire(string name, string command, string? directory = null)
    {
        var dir = directory ?? RuntimeDir();
        var socket = Path.Combine(dir, name + ".sock");
        // The other instance may be starting (lock taken, not listening yet) or ending: retry for a moment.
        for (var attempt = 0; attempt < 30; attempt++)
        {
            try
            {
                return new SingleInstance(new FileStream(Path.Combine(dir, name + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None), socket);
            }
            catch (IOException) { /* locked */ }
            if (Send(socket, command)) return null;
            Thread.Sleep(100);
        }
        return null;
    }

    private static bool Send(string path, string command)
    {
        try
        {
            using var s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            s.Connect(new UnixDomainSocketEndPoint(path));
            s.Send(Encoding.UTF8.GetBytes(command));
            return true;
        }
        catch (SocketException) { return false; }
    }

    public void Listen(Action<string> onCommand)
    {
        try
        {
            File.Delete(_socketPath); // left over after a crash; the lock proves nobody uses it
            _listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            _listener.Bind(new UnixDomainSocketEndPoint(_socketPath));
            File.SetUnixFileMode(_socketPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            _listener.Listen(4);
            _ = AcceptAsync(_listener, onCommand);
        }
        catch (Exception e) when (e is SocketException or IOException) { LinuxPaths.LogError(e); }
    }

    private static async Task AcceptAsync(Socket listener, Action<string> onCommand)
    {
        var buffer = new byte[64];
        while (true)
        {
            try
            {
                using var client = await listener.AcceptAsync().ConfigureAwait(false);
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                var n = await client.ReceiveAsync(buffer, timeout.Token).ConfigureAwait(false);
                if (n > 0) onCommand(Encoding.UTF8.GetString(buffer, 0, n));
            }
            catch (ObjectDisposedException) { return; }
            catch (OperationCanceledException) { }
            catch (SocketException e) when (e.SocketErrorCode is SocketError.OperationAborted or SocketError.Interrupted) { return; }
            catch (SocketException) { }
        }
    }

    public void Dispose()
    {
        if (_listener is not null)
        {
            _listener.Dispose();
            try { File.Delete(_socketPath); } catch (IOException) { }
        }
        _lock.Dispose();
    }
}
