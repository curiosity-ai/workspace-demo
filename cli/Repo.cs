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

    // ── Deployment-pinned tokens ────────────────────────────────────────────────
    // When these are set, the workspace container accepts the exact value as a
    // valid bearer token for the matching surface, so deploys can run from scratch
    // without first logging into the admin UI to mint a token.

    public const string LibraryTokenVar   = "MSK_LIBRARY_TOKEN";   // graph + definitions uploads
    public const string InterfaceTokenVar = "MSK_INTERFACE_TOKEN"; // front-end upload
    public const string EndpointsTokenVar = "MSK_ENDPOINTS_TOKEN"; // calling custom REST endpoints

    /// <summary>
    /// Promotes the deployment-pinned tokens into the standard token variables when
    /// the latter are unset/placeholder, so the connector subprocess and the upload
    /// commands can use the pinned values without anyone minting a token in the UI.
    /// A real (non-placeholder) explicit token always wins over the pinned one.
    /// </summary>
    public static void ResolveTokens()
    {
        Promote("CURIOSITY_API_TOKEN", LibraryTokenVar);
        Promote("INTERFACE_UPLOAD_TOKEN", InterfaceTokenVar);

        static void Promote(string targetVar, string pinnedVar)
        {
            if (!IsPlaceholder(Environment.GetEnvironmentVariable(targetVar)))
                return; // an explicit token is already set — respect it
            var pinned = Environment.GetEnvironmentVariable(pinnedVar);
            if (IsPlaceholder(pinned))
                return; // no usable pinned token
            Environment.SetEnvironmentVariable(targetVar, pinned);
        }
    }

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
