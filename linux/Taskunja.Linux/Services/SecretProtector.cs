using System.Security.Cryptography;
using System.Text;
using Tmds.DBus.Protocol;
using Taskunja.Core.Data;

namespace Taskunja.App.Services;

/// <summary>
/// Encrypts the session (AES-GCM). The key lives in the desktop keyring (GNOME Keyring, KWallet, KeePassXC …
/// via the Secret Service API). Without a keyring it is kept in a file only the user can read.
/// </summary>
internal sealed class SecretProtector(string dataDir, bool useKeyring) : ISecretProtector
{
    private const string KeyringScheme = "keyring:", FileScheme = "file:";
    private byte[]? _keyringKey;

    private string KeyFile => Path.Combine(dataDir, "session.key");

    public string Protect(string plain)
    {
        if (useKeyring)
        {
            try
            {
                _keyringKey ??= Keyring.Read();
                if (_keyringKey is null)
                {
                    var key = RandomNumberGenerator.GetBytes(32);
                    Keyring.Write(key);
                    _keyringKey = key;
                }
                return KeyringScheme + Encrypt(_keyringKey, plain);
            }
            catch (Exception) { /* no keyring on this system: use the file */ }
        }
        return FileScheme + Encrypt(ReadKeyFile() ?? CreateKeyFile(), plain);
    }

    public string? Unprotect(string protectedValue)
    {
        try
        {
            if (protectedValue.StartsWith(KeyringScheme, StringComparison.Ordinal))
            {
                _keyringKey ??= Keyring.Read();
                return _keyringKey is null ? null : Decrypt(_keyringKey, protectedValue[KeyringScheme.Length..]);
            }
            if (protectedValue.StartsWith(FileScheme, StringComparison.Ordinal) && ReadKeyFile() is { } key)
                return Decrypt(key, protectedValue[FileScheme.Length..]);
        }
        catch (Exception e) { LinuxPaths.LogError(e); }
        return null;
    }

    private byte[]? ReadKeyFile() => File.Exists(KeyFile) && File.ReadAllBytes(KeyFile) is { Length: 32 } key ? key : null;

    private byte[] CreateKeyFile()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        File.Delete(KeyFile);
        using var file = new FileStream(KeyFile, new FileStreamOptions
        {
            Mode = FileMode.CreateNew, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
        });
        file.Write(key);
        return key;
    }

    private static string Encrypt(byte[] key, string plain)
    {
        var data = Encoding.UTF8.GetBytes(plain);
        var result = new byte[12 + 16 + data.Length]; // nonce, tag, cipher text
        RandomNumberGenerator.Fill(result.AsSpan(0, 12));
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(result.AsSpan(0, 12), data, result.AsSpan(28), result.AsSpan(12, 16));
        return Convert.ToBase64String(result);
    }

    private static string Decrypt(byte[] key, string value)
    {
        var data = Convert.FromBase64String(value);
        var plain = new byte[data.Length - 28];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(data.AsSpan(0, 12), data.AsSpan(28), data.AsSpan(12, 16), plain);
        return Encoding.UTF8.GetString(plain);
    }
}

/// <summary>Minimal client for the freedesktop.org Secret Service API (one key for Taskunja).</summary>
internal static class Keyring
{
    private const string Service = "org.freedesktop.secrets", Root = "/org/freedesktop/secrets", Prefix = "org.freedesktop.Secret.";

    /// <summary>Unlocking may ask the user for the keyring password, so allow some time.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(90);

    public static byte[]? Read() => Run(ReadAsync);

    public static void Write(byte[] key) => Run(async bus => { await WriteAsync(bus, key).ConfigureAwait(false); return true; });

    private static T Run<T>(Func<DBusConnection, Task<T>> action) => Task.Run(async () =>
    {
        using var bus = new DBusConnection(DBusAddress.Session ?? throw new InvalidOperationException("No session bus"));
        await bus.ConnectAsync().ConfigureAwait(false);
        return await action(bus).WaitAsync(Timeout).ConfigureAwait(false);
    }).GetAwaiter().GetResult();

    private static void WriteAttributes(ref MessageWriter w)
    {
        var dict = w.WriteDictionaryStart();
        w.WriteDictionaryEntryStart();
        w.WriteString("application");
        w.WriteString(Program.AppId);
        w.WriteDictionaryEnd(dict);
    }

    private static async Task<byte[]?> ReadAsync(DBusConnection bus)
    {
        var (unlocked, locked) = await bus.CallMethodAsync(Search(), static (Message m, object? _) =>
        {
            var r = m.GetBodyReader();
            return (r.ReadArrayOfObjectPath(), r.ReadArrayOfObjectPath());
        }).ConfigureAwait(false);

        string item;
        if (unlocked.Length > 0) item = unlocked[0].ToString();
        else if (locked.Length > 0)
        {
            item = locked[0].ToString();
            await UnlockAsync(bus, item).ConfigureAwait(false);
        }
        else return null;

        var session = await OpenSessionAsync(bus).ConfigureAwait(false);
        return await bus.CallMethodAsync(GetSecret(), static (Message m, object? _) =>
        {
            var r = m.GetBodyReader();
            r.AlignStruct();
            r.ReadObjectPath();
            r.ReadArrayOfByte();
            return r.ReadArrayOfByte();
        }).ConfigureAwait(false);

        MessageBuffer Search()
        {
            var w = bus.GetMessageWriter();
            w.WriteMethodCallHeader(Service, Root, Prefix + "Service", "SearchItems", "a{ss}");
            WriteAttributes(ref w);
            var message = w.CreateMessage();
            w.Dispose();
            return message;
        }

        MessageBuffer GetSecret()
        {
            using var w = bus.GetMessageWriter();
            w.WriteMethodCallHeader(Service, item, Prefix + "Item", "GetSecret", "o");
            w.WriteObjectPath(session);
            return w.CreateMessage();
        }
    }

    private static async Task WriteAsync(DBusConnection bus, byte[] key)
    {
        const string collection = Root + "/aliases/default";
        await UnlockAsync(bus, collection).ConfigureAwait(false);
        var session = await OpenSessionAsync(bus).ConfigureAwait(false);
        var prompt = await bus.CallMethodAsync(Create(), static (Message m, object? _) =>
        {
            var r = m.GetBodyReader();
            r.ReadObjectPath();
            return r.ReadObjectPathAsString();
        }).ConfigureAwait(false);
        await PromptAsync(bus, prompt).ConfigureAwait(false);

        MessageBuffer Create()
        {
            var w = bus.GetMessageWriter();
            w.WriteMethodCallHeader(Service, collection, Prefix + "Collection", "CreateItem", "a{sv}(oayays)b");
            var properties = w.WriteDictionaryStart();
            w.WriteDictionaryEntryStart();
            w.WriteString(Prefix + "Item.Label");
            w.WriteVariantString("Taskunja");
            w.WriteDictionaryEntryStart();
            w.WriteString(Prefix + "Item.Attributes");
            w.WriteSignature("a{ss}");
            WriteAttributes(ref w);
            w.WriteDictionaryEnd(properties);
            w.WriteStructureStart();
            w.WriteObjectPath(session);
            w.WriteArray(Array.Empty<byte>());
            w.WriteArray(key);
            w.WriteString("application/octet-stream");
            w.WriteBool(true); // replace
            var message = w.CreateMessage();
            w.Dispose();
            return message;
        }
    }

    private static Task<string> OpenSessionAsync(DBusConnection bus)
    {
        using var w = bus.GetMessageWriter();
        w.WriteMethodCallHeader(Service, Root, Prefix + "Service", "OpenSession", "sv");
        w.WriteString("plain"); // the session bus is private to the user
        w.WriteVariantString("");
        return bus.CallMethodAsync(w.CreateMessage(), static (Message m, object? _) =>
        {
            var r = m.GetBodyReader();
            r.ReadVariantValue();
            return r.ReadObjectPathAsString();
        });
    }

    private static async Task UnlockAsync(DBusConnection bus, string path)
    {
        var prompt = await bus.CallMethodAsync(Unlock(), static (Message m, object? _) =>
        {
            var r = m.GetBodyReader();
            r.ReadArrayOfObjectPath();
            return r.ReadObjectPathAsString();
        }).ConfigureAwait(false);
        await PromptAsync(bus, prompt).ConfigureAwait(false);

        MessageBuffer Unlock()
        {
            using var w = bus.GetMessageWriter();
            w.WriteMethodCallHeader(Service, Root, Prefix + "Service", "Unlock", "ao");
            w.WriteArray(new[] { new ObjectPath(path) });
            return w.CreateMessage();
        }
    }

    /// <summary>Lets the keyring ask the user (password, confirmation); "/" means nothing to ask.</summary>
    private static async Task PromptAsync(DBusConnection bus, string prompt)
    {
        if (prompt == "/") return;
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var watch = await bus.AddMatchAsync(
            new MatchRule { Type = MessageType.Signal, Path = prompt, Interface = Prefix + "Prompt", Member = "Completed" },
            static (Message m, object? _) => m.GetBodyReader().ReadBool(),
            (Notification<bool> n) => { if (n.HasValue) done.TrySetResult(!n.Value); }, false).ConfigureAwait(false);
        await bus.CallMethodAsync(Show()).ConfigureAwait(false);
        if (!await done.Task.ConfigureAwait(false)) throw new OperationCanceledException("Keyring prompt dismissed");

        MessageBuffer Show()
        {
            using var w = bus.GetMessageWriter();
            w.WriteMethodCallHeader(Service, prompt, Prefix + "Prompt", "Prompt", "s");
            w.WriteString("");
            return w.CreateMessage();
        }
    }
}
