using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace McpDemo.Cli;

/// <summary>
/// Shared workspace operations reused across commands: HTTP readiness probe,
/// building/running the .NET projects, and the two curiosity-cli uploads. All
/// project/folder locations come from the <see cref="DemoManifest"/> so the CLI can
/// target any demo folder.
/// </summary>
internal static class Workspace
{
    /// <summary>Returns true if the workspace answers an HTTP request (replaces the curl probe).</summary>
    public static async Task<bool> IsReachableAsync(string url, int timeoutSeconds = 5)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
            using var response = await http.GetAsync(url);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Polls <paramref name="url"/> every 2s until it answers or the timeout elapses.
    /// If <paramref name="isAlive"/> is supplied and returns false (the process/container
    /// died), waiting stops early and returns false.
    /// </summary>
    public static async Task<bool> WaitUntilReachableAsync(
        string url, int timeoutSeconds, Func<bool>? isAlive = null)
    {
        var maxAttempts = Math.Max(1, timeoutSeconds / 2);
        for (int i = 1; i <= maxAttempts; i++)
        {
            if (await IsReachableAsync(url))
                return true;
            if (isAlive != null && !isAlive())
                return false;
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
        return false;
    }

    /// <summary>Prints the last <paramref name="lines"/> lines of a log file (best effort).</summary>
    public static void DumpLogTail(string logFile, int lines = 60)
    {
        try
        {
            if (!File.Exists(logFile))
                return;
            var all = File.ReadAllLines(logFile);
            var start = Math.Max(0, all.Length - lines);
            Out.Error($"--- last {all.Length - start} lines of {logFile} ---");
            for (int i = start; i < all.Length; i++)
                Out.Error(all[i]);
        }
        catch
        {
            // Best effort — a missing/locked log file must not mask the real error.
        }
    }

    public static void RunDataConnector(DemoManifest demo)
    {
        Out.Step("Running data connector...");

        // Bridge env vars for the connector subprocess (it inherits the CLI's environment):
        //   CURIOSITY_API_TOKEN    — older connectors read this instead of MSK_LIBRARY_TOKEN
        //   CURIOSITY_CONNECTOR_NAME — so the manifest's connectorName is actually used
        // Only set when not already provided, so an explicit env value still wins.
        var libraryToken = Repo.Get(Repo.LibraryTokenVar);
        if (!Repo.IsPlaceholder(libraryToken) &&
            string.IsNullOrWhiteSpace(Repo.Get("CURIOSITY_API_TOKEN")))
            Environment.SetEnvironmentVariable("CURIOSITY_API_TOKEN", libraryToken);

        if (!string.IsNullOrWhiteSpace(demo.ConnectorName) &&
            string.IsNullOrWhiteSpace(Repo.Get("CURIOSITY_CONNECTOR_NAME")))
            Environment.SetEnvironmentVariable("CURIOSITY_CONNECTOR_NAME", demo.ConnectorName);

        // Run with the demo folder as the working directory so the connector resolves
        // its data files (relative paths) against the demo, not the CLI's own repo.
        Proc.Run("dotnet",
            new[] { "run", "--project", demo.DataConnectorPath },
            workingDir: Repo.SourceDir);
    }

    public static void BuildFrontEnd(DemoManifest demo)
    {
        Out.Step("Building front-end...");
        Proc.Run("dotnet", "build", demo.FrontEndPath, "-c", "Release");
    }

    public static void UploadFrontEnd(string url, string interfaceToken, DemoManifest demo)
    {
        var cli = CuriosityCli.EnsureInstalled();
        Out.Step($"Uploading front-end to {url} ...");
        Proc.Run(cli,
            "upload-front-end", "-s", url, "-t", interfaceToken, "-p", demo.FrontEndOutputPath);
    }

    public static void UploadDefinitions(string url, string apiToken, DemoManifest demo)
    {
        var cli = CuriosityCli.EnsureInstalled();
        Out.Step("Uploading workspace definitions (endpoints + config + NLP + search)...");
        Proc.Run(cli,
            "import-workspace-definitions", "-s", url, "-t", apiToken,
            "--import-path", demo.WorkspaceDefinitionsPath, "--zip", "true");
    }
}
