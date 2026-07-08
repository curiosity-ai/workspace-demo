using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace McpDemo.Cli;

/// <summary>
/// Repo-level helpers: locating the repository root, loading <c>.env</c>, reading
/// environment values, and detecting the project name from the solution file.
/// </summary>
internal static class Repo
{
    private static string? _rootDir;
    private static string? _sourceDirOverride;

    /// <summary>
    /// Repository root — the nearest ancestor of the current directory that
    /// contains a <c>.sln</c> file. Falls back to the current directory. This is the
    /// CLI's own repo, and is where <c>.env</c> (tokens) is loaded from.
    /// </summary>
    public static string RootDir => _rootDir ??= FindRootDir();

    /// <summary>
    /// The demo folder the CLI operates on — the directory that holds
    /// <c>demo.json</c>, the data connector, front-end, and workspace-definitions.
    /// Resolved from <c>--source</c> (via <see cref="SetSourceDir"/>), then the
    /// <c>DEMO_DIR</c> environment variable, and finally <see cref="RootDir"/> (so the
    /// CLI keeps working from its own repo with no extra flags).
    /// </summary>
    public static string SourceDir =>
        _sourceDirOverride
        ?? (string.IsNullOrWhiteSpace(Get("DEMO_DIR")) ? null : Path.GetFullPath(Get("DEMO_DIR")!))
        ?? RootDir;

    /// <summary>Sets the demo folder from the <c>--source</c> option (null/empty clears it).</summary>
    public static void SetSourceDir(string? dir)
        => _sourceDirOverride = string.IsNullOrWhiteSpace(dir) ? null : Path.GetFullPath(dir);

    /// <summary>
    /// Which backend starts the workspace when it isn't already running: <c>docker</c>
    /// (default) or <c>native</c> (<c>dotnet run</c> on the demo's workspace project).
    /// Resolved from <c>--backend</c> (via <see cref="SetBackend"/>), then the
    /// <c>CURIOSITY_BACKEND</c> environment variable, defaulting to <c>docker</c>.
    /// </summary>
    public const string BackendVar = "CURIOSITY_BACKEND";
    private static string? _backendOverride;

    public static string Backend =>
        _backendOverride ?? Get(BackendVar, "docker");

    /// <summary>Sets the backend from the <c>--backend</c> option (null/empty clears it).</summary>
    public static void SetBackend(string? backend)
        => _backendOverride = string.IsNullOrWhiteSpace(backend) ? null : backend.Trim();

    private static string FindRootDir()
    {
        var dir = Directory.GetCurrentDirectory();
        for (int i = 0; i < 8 && dir != null; i++)
        {
            if (Directory.EnumerateFiles(dir, "*.sln").Any())
                return dir;
            dir = Directory.GetParent(dir)?.FullName;
        }
        return Directory.GetCurrentDirectory();
    }

    /// <summary>
    /// Loads <c>.env</c> from the repo root into the process environment.
    /// Existing environment variables are not overwritten (env wins over file),
    /// matching the shell scripts' <c>set -a; source .env</c> behaviour.
    /// </summary>
    public static void LoadDotEnv()
    {
        var envFile = Path.Combine(RootDir, ".env");
        if (!File.Exists(envFile))
            return;

        foreach (var line in File.ReadAllLines(envFile))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("#"))
                continue;
            var eq = trimmed.IndexOf('=');
            if (eq < 0)
                continue;
            var key = trimmed.Substring(0, eq).Trim();
            var val = trimmed.Substring(eq + 1).Trim().Trim('"').Trim('\'');
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
                Environment.SetEnvironmentVariable(key, val);
        }
    }

    public static string? Get(string key) => Environment.GetEnvironmentVariable(key);

    public static string Get(string key, string fallback)
    {
        var val = Environment.GetEnvironmentVariable(key);
        return string.IsNullOrWhiteSpace(val) ? fallback : val;
    }

    public static string CuriosityUrl => Get("CURIOSITY_URL", "http://localhost:8080/");

    /// <summary>
    /// Returns true when the value is unset or still holds a placeholder from
    /// <c>.env.example</c> (e.g. <c>replace-with-api-token</c>).
    /// </summary>
    public static bool IsPlaceholder(string? value)
        => string.IsNullOrWhiteSpace(value) || value!.StartsWith("replace-with-");

    // ── JWT signing key + deployment-pinned tokens ──────────────────────────────
    // When these are set, the workspace accepts the pinned tokens as valid bearer
    // tokens for the matching surface, so deploys can run from scratch without first
    // logging into the admin UI to mint a token. The server validates each pinned
    // token's JWT signature (an arbitrary string is rejected), deriving its key from
    // MSK_JWT_KEY — so that same key must be passed to the container and used to mint
    // the tokens (curiosity-cli mint-token -k $MSK_JWT_KEY).

    public const string JwtKeyVar         = "MSK_JWT_KEY";         // signing key for the pinned tokens
    public const string LibraryTokenVar   = "MSK_LIBRARY_TOKEN";   // graph + definitions uploads
    public const string InterfaceTokenVar = "MSK_INTERFACE_TOKEN"; // front-end upload
    public const string EndpointsTokenVar = "MSK_ENDPOINTS_TOKEN"; // calling custom REST endpoints

    /// <summary>The pinned tokens that are actually set, as (name, value) pairs.</summary>
    public static IEnumerable<(string Name, string Value)> PinnedTokens()
    {
        foreach (var name in new[] { LibraryTokenVar, InterfaceTokenVar, EndpointsTokenVar })
        {
            var value = Get(name);
            if (!IsPlaceholder(value))
                yield return (name, value!);
        }
    }

    /// <summary>Project name detected from the single <c>*.sln</c> in the demo folder.</summary>
    public static string DetectProjectName()
    {
        var sln = Directory.EnumerateFiles(SourceDir, "*.sln").FirstOrDefault()
                  ?? throw new CliException($"No .sln file found in {SourceDir}");
        return Path.GetFileNameWithoutExtension(sln);
    }
}
