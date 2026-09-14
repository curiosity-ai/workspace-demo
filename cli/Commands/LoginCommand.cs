using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace McpDemo.Cli.Commands;

/// <summary>
/// Signs in to the workspace (<c>POST /api/login/create</c>) and issues one long-lived
/// bearer token per surface, printing them as <c>.env</c> lines. <c>run-demo</c> does this
/// on its own; this command exists so the standalone tools that read the tokens straight
/// from the environment (data connector, workspace cleaner, <c>curiosity-cli</c>) can get
/// one without going through the admin UI. Tokens are always issued fresh here, even when
/// <c>MSK_*_TOKEN</c> is already set.
/// </summary>
internal static class LoginCommand
{
    public static async Task RunAsync(bool save)
    {
        var tokens = new List<(string Name, string Value)>();
        foreach (var surface in new[] { TokenSurface.Library, TokenSurface.Interface, TokenSurface.Endpoints })
            tokens.Add((WorkspaceTokens.EnvVar(surface), await WorkspaceTokens.GetAsync(surface, force: true)));

        Out.Info(string.Empty);
        foreach (var (name, value) in tokens)
            Out.Info($"{name}={value}");
        Out.Info(string.Empty);

        if (!save)
        {
            Out.Info($"Copy the lines above into {Path.Combine(Repo.RootDir, ".env")}, " +
                     "or re-run with --save to write them there.");
            return;
        }

        var envFile = Path.Combine(Repo.RootDir, ".env");
        SaveToEnv(envFile, tokens);
        Out.Info($"Wrote {tokens.Count} tokens to {envFile}.");
    }

    /// <summary>Replaces each <c>NAME=</c> line in <c>.env</c>, appending the ones not present.</summary>
    private static void SaveToEnv(string envFile, List<(string Name, string Value)> tokens)
    {
        var lines = File.Exists(envFile)
            ? File.ReadAllLines(envFile).ToList()
            : new List<string>();

        foreach (var (name, value) in tokens)
        {
            var index = lines.FindIndex(l => l.TrimStart().StartsWith(name + "=", StringComparison.Ordinal));
            if (index >= 0)
                lines[index] = $"{name}={value}";
            else
                lines.Add($"{name}={value}");
        }

        File.WriteAllLines(envFile, lines);
    }
}
