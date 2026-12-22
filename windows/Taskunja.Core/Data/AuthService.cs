using Taskunja.Core.Api;

namespace Taskunja.Core.Data;

public sealed class AuthService(SettingsStore settings)
{
    public async Task<(string ApiUrl, InfoDto Info)> CheckServerAsync(string input, CancellationToken ct = default)
    {
        var url = VikunjaClient.NormalizeServerUrl(input);
        var info = await new VikunjaClient(url, () => null).InfoAsync(ct).ConfigureAwait(false);
        return (url, info);
    }

    /// <summary>
    /// Password login. With <paramref name="createApiToken"/> Taskunja creates its own long-lived API token
    /// (all permissions the server offers) so the session does not expire; falls back to the JWT.
    /// </summary>
    public async Task<Session> LoginWithPasswordAsync(string apiUrl, string username, string password, string? totp, bool createApiToken, CancellationToken ct = default)
    {
        var jwt = await new VikunjaClient(apiUrl, () => null).LoginAsync(username.Trim(), password, totp, ct).ConfigureAwait(false);
        var authed = new VikunjaClient(apiUrl, () => jwt);
        var user = await authed.UserAsync(ct).ConfigureAwait(false);
        var token = jwt;
        long tokenId = 0;
        if (createApiToken)
        {
            try
            {
                var routes = await authed.RoutesAsync(ct).ConfigureAwait(false);
                var created = await authed.CreateTokenAsync(new ApiTokenCreate
                {
                    Title = $"Taskunja {VikunjaClient.PlatformName} ({Environment.MachineName})",
                    Permissions = routes.ToDictionary(r => r.Key, r => r.Value.Keys.ToList()),
                    ExpiresAt = "2099-12-31T23:59:59Z",
                }, ct).ConfigureAwait(false);
                if (!string.IsNullOrEmpty(created.Token))
                {
                    await new VikunjaClient(apiUrl, () => created.Token).UserAsync(ct).ConfigureAwait(false);
                    token = created.Token;
                    tokenId = created.Id;
                }
            }
            catch (Exception) { /* keep the JWT */ }
        }
        var session = new Session(apiUrl, token, tokenId, user.Username, user.DisplayName);
        settings.SetSession(session);
        return session;
    }

    public async Task<Session> LoginWithTokenAsync(string apiUrl, string token, CancellationToken ct = default)
    {
        var user = await new VikunjaClient(apiUrl, () => token.Trim()).UserAsync(ct).ConfigureAwait(false);
        var session = new Session(apiUrl, token.Trim(), 0, user.Username, user.DisplayName);
        settings.SetSession(session);
        return session;
    }

    /// <summary>Revokes the token Taskunja created (best effort) and forgets the session.</summary>
    public async Task LogoutAsync()
    {
        if (settings.Session is { TokenId: > 0 } s)
        {
            try { await new VikunjaClient(s.ApiUrl, () => s.Token).DeleteTokenAsync(s.TokenId).ConfigureAwait(false); }
            catch (Exception) { }
        }
        settings.SetSession(null);
    }
}
