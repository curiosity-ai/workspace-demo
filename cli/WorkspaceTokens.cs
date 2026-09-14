using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace McpDemo.Cli;

/// <summary>The workspace surfaces a bearer token can be issued for.</summary>
internal enum TokenSurface
{
    /// <summary>Graph access: data connector, definitions upload, admin configuration.</summary>
    Library,

    /// <summary>Front-end (h5 bundle) upload.</summary>
    Interface,

    /// <summary>Calling custom REST endpoints.</summary>
    Endpoints,
}

/// <summary>
/// Obtains the bearer tokens a deploy needs by signing in to the workspace, instead of
/// requiring pre-minted tokens signed with a shared JWT key.
///
/// The flow mirrors what the admin UI does:
///   1. <c>POST /api/login/create</c> with <c>{ Username, Password }</c> -> a session JWT.
///   2. <c>GET /api/library/token</c> (and its per-surface siblings) with that JWT as the
///      bearer token -> a long-lived token for the surface.
///
/// An <c>MSK_*_TOKEN</c> that is already set in the environment (a token created in the
/// admin UI, or one issued by an earlier step of the same run) always wins, so nothing is
/// issued twice and hand-managed tokens keep working.
/// </summary>
internal static class WorkspaceTokens
{
    /// <summary>Workspace account used to sign in (default: the fresh-install admin).</summary>
    public const string UsernameVar = "CURIOSITY_USERNAME";
    public const string PasswordVar = "CURIOSITY_PASSWORD";

    /// <summary>Lifetime, in days, of the tokens issued here.</summary>
    public const string TokenDaysVar = "CURIOSITY_TOKEN_DAYS";

    private const int DefaultTokenDays = 365;

    private static string? _session;

    public static Task<string> LibraryAsync()   => GetAsync(TokenSurface.Library);
    public static Task<string> InterfaceAsync() => GetAsync(TokenSurface.Interface);
    public static Task<string> EndpointsAsync() => GetAsync(TokenSurface.Endpoints);

    /// <summary>The <c>MSK_*_TOKEN</c> environment variable each surface is read from / cached in.</summary>
    public static string EnvVar(TokenSurface surface) => surface switch
    {
        TokenSurface.Library   => Repo.LibraryTokenVar,
        TokenSurface.Interface => Repo.InterfaceTokenVar,
        TokenSurface.Endpoints => Repo.EndpointsTokenVar,
        _ => throw new ArgumentOutOfRangeException(nameof(surface)),
    };

    /// <summary>
    /// Returns the token for <paramref name="surface"/>: the one already in the
    /// environment, or a freshly issued one. Issued tokens are written back into the
    /// process environment so later steps — and the data-connector subprocess, which
    /// reads <c>MSK_LIBRARY_TOKEN</c> itself — reuse the same token.
    /// Pass <paramref name="force"/> to always issue a new token, ignoring the
    /// environment (what the <c>login</c> command does).
    /// </summary>
    public static async Task<string> GetAsync(TokenSurface surface, bool force = false)
    {
        var name = EnvVar(surface);

        if (!force)
        {
            var existing = Repo.Get(name);
            if (!Repo.IsPlaceholder(existing))
                return existing!;
        }

        var session = await SignInAsync();
        var token = await IssueAsync(surface, session);

        Environment.SetEnvironmentVariable(name, token);
        Out.Info($"  issued {name} (valid for {TokenDays} days)");
        return token;
    }

    /// <summary>Signs in once per run and caches the session JWT.</summary>
    private static async Task<string> SignInAsync()
    {
        if (_session is not null)
            return _session;

        var username = Repo.Get(UsernameVar, "admin");
        var password = Repo.Get(PasswordVar, "admin");

        Out.Step($"Signing in to {Repo.CuriosityUrl} as '{username}' to issue workspace tokens...");

        // Serialized up front (rather than PostAsJsonAsync) so the request carries a
        // Content-Length instead of being chunked.
        var body = new StringContent(
            JsonSerializer.Serialize(new LoginRequest(username, password)),
            Encoding.UTF8, "application/json");

        using var http = NewClient();
        using var response = await Send(
            () => http.PostAsync(BaseUrl + "api/login/create", body), "sign in");

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new CliException(
                $"The workspace rejected the sign-in for '{username}'.\n" +
                $"Set {UsernameVar} / {PasswordVar} in {Repo.RootDir}/.env (a fresh workspace " +
                "starts with admin/admin), or, if the account uses SSO or two-factor auth, create " +
                $"the tokens in the admin UI and set the MSK_*_TOKEN values instead.\n" +
                $"See {Repo.RootDir}/docs/API-KEYS.md");

        await EnsureSuccess(response, "sign in");

        var token = Unquote(await response.Content.ReadAsStringAsync());
        if (string.IsNullOrWhiteSpace(token))
            throw new CliException("The workspace returned an empty session token from /api/login/create.");

        return _session = token;
    }

    /// <summary>Creates a long-lived token for one surface, authorized by the session JWT.</summary>
    private static async Task<string> IssueAsync(TokenSurface surface, string session)
    {
        // Same endpoints the admin UI's token screen calls (Mosaik.API.Tokens).
        var path = surface switch
        {
            TokenSurface.Library   => "api/library/token",
            TokenSurface.Interface => "api/library/token-front-end-upload",
            TokenSurface.Endpoints => "api/endpoints/token/*",  // '*' = any endpoint path
            _ => throw new ArgumentOutOfRangeException(nameof(surface)),
        };
        var purpose = $"{DemoManifest.Load().Name} CLI ({surface.ToString().ToLowerInvariant()})";
        var url = $"{BaseUrl}{path}?purpose={Uri.EscapeDataString(purpose)}&duration={TokenDays}";

        using var http = NewClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session);

        using var response = await Send(() => http.GetAsync(url), $"issue the {surface} token");

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new CliException(
                $"The signed-in account is not allowed to issue a {surface} token.\n" +
                "Use a system-admin account (the deploy's admin calls need one), or create the " +
                $"tokens in the admin UI and set the MSK_*_TOKEN values in {Repo.RootDir}/.env.");

        await EnsureSuccess(response, $"issue the {surface} token");

        var token = Unquote(await response.Content.ReadAsStringAsync());
        if (string.IsNullOrWhiteSpace(token))
            throw new CliException($"The workspace returned an empty {surface} token from /{path}.");

        return token;
    }

    private sealed record LoginRequest(string Username, string Password);

    private static string BaseUrl =>
        Repo.CuriosityUrl.EndsWith("/", StringComparison.Ordinal)
            ? Repo.CuriosityUrl
            : Repo.CuriosityUrl + "/";

    private static int TokenDays =>
        int.TryParse(Repo.Get(TokenDaysVar), out var days) && days > 0 ? days : DefaultTokenDays;

    private static HttpClient NewClient() => new() { Timeout = TimeSpan.FromMinutes(2) };

    /// <summary>Turns a transport failure (workspace down, DNS, TLS) into a readable message.</summary>
    private static async Task<HttpResponseMessage> Send(
        Func<Task<HttpResponseMessage>> send, string what)
    {
        try
        {
            return await send();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new CliException(
                $"Could not reach the workspace at {Repo.CuriosityUrl} to {what}: {ex.Message}");
        }
    }

    private static async Task EnsureSuccess(HttpResponseMessage response, string what)
    {
        if (response.IsSuccessStatusCode)
            return;

        var body = (await response.Content.ReadAsStringAsync()).Trim();
        if (body.Length > 200)
            body = body.Substring(0, 200) + "...";

        throw new CliException(
            $"Failed to {what}: HTTP {(int)response.StatusCode} {response.ReasonPhrase}" +
            (body.Length == 0 ? "" : $"\n{body}"));
    }

    /// <summary>The token endpoints answer with JSON, so a raw token comes back quoted.</summary>
    private static string Unquote(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"')
        {
            try
            {
                return JsonSerializer.Deserialize<string>(trimmed)?.Trim() ?? string.Empty;
            }
            catch (JsonException)
            {
                return trimmed.Trim('"');
            }
        }
        return trimmed;
    }
}
