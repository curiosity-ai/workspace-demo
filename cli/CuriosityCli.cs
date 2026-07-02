using System;
using System.IO;

namespace McpDemo.Cli;

/// <summary>
/// Resolves the <c>curiosity-cli</c> global tool, installing it when missing and
/// updating it when older than <see cref="MinVersion"/> (the first version that
/// ships the <c>import-workspace-definitions</c> command the CLI depends on).
/// </summary>
internal static class CuriosityCli
{
    private const string PackageId = "Curiosity.CLI";

    /// <summary>Oldest curiosity-cli that supports import-workspace-definitions.</summary>
    private static readonly Version MinVersion = new(26, 6, 0);

    private static string? _resolvedPath;

    /// <summary>
    /// Returns the path to an up-to-date curiosity-cli, installing or updating the
    /// global tool first when needed. Throws <see cref="CliException"/> if the tool
    /// cannot be installed (e.g. no network) so callers fail with a clear hint.
    /// </summary>
    public static string EnsureInstalled()
    {
        if (_resolvedPath is not null)
            return _resolvedPath;

        var path = Resolve();

        if (path is null)
        {
            Out.Step("curiosity-cli not found - installing the global tool...");
            RunDotnetTool("install");
            path = Resolve()
                ?? throw new CliException(
                    "curiosity-cli was installed but could not be located. " +
                    "Make sure the dotnet tools folder is on PATH (usually ~/.dotnet/tools), " +
                    $"or install manually: dotnet tool install --global {PackageId}");
        }
        else if (InstalledVersion(path) is { } version && version < MinVersion)
        {
            Out.Step($"curiosity-cli {version} is older than required {MinVersion} - updating...");
            RunDotnetTool("update");

            var updated = InstalledVersion(path);
            if (updated is null || updated < MinVersion)
                throw new CliException(
                    $"curiosity-cli is still older than {MinVersion} after updating. " +
                    $"Update manually: dotnet tool update --global {PackageId}");
        }

        return _resolvedPath = path;
    }

    /// <summary>PATH lookup with a fallback to the default dotnet tools folder, which
    /// is not always on PATH right after a first-time install.</summary>
    private static string? Resolve()
    {
        if (Proc.Which("curiosity-cli") is { } onPath)
            return onPath;

        var toolsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dotnet", "tools");
        foreach (var ext in new[] { "", ".exe" })
        {
            var candidate = Path.Combine(toolsDir, "curiosity-cli" + ext);
            if (File.Exists(candidate))
                return candidate;
        }
        return null;
    }

    /// <summary>Parses <c>curiosity-cli --version</c> (e.g. "26.6.2362+sha"). Null if it can't be read.</summary>
    private static Version? InstalledVersion(string path)
    {
        var (exit, output) = Proc.Capture(path, "--version");
        if (exit != 0 || string.IsNullOrWhiteSpace(output))
            return null;

        var raw = output.Split('+', ' ')[0];
        return Version.TryParse(raw, out var version) ? version : null;
    }

    private static void RunDotnetTool(string verb)
    {
        try
        {
            Proc.Run("dotnet", "tool", verb, "--global", PackageId);
        }
        catch (CliException ex)
        {
            throw new CliException(
                $"Failed to {verb} the {PackageId} global tool. " +
                $"Run manually: dotnet tool {verb} --global {PackageId}\n{ex.Message}");
        }
    }
}
