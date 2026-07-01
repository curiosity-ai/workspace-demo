using System;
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
    private const string CuriosityCliHint =
        "Install Curiosity CLI: dotnet tool install --global Curiosity.CLI";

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

    public static void RunDataConnector(DemoManifest demo)
    {
        Out.Step("Running data connector...");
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
        Proc.Require("curiosity-cli", CuriosityCliHint);
        Out.Step($"Uploading front-end to {url} ...");
        Proc.Run("curiosity-cli",
            "upload-front-end", "-s", url, "-t", interfaceToken, "-p", demo.FrontEndOutputPath);
    }

    public static void UploadDefinitions(string url, string apiToken, DemoManifest demo)
    {
        Proc.Require("curiosity-cli", CuriosityCliHint);
        Out.Step("Uploading workspace definitions (endpoints + config + NLP + search)...");
        Proc.Run("curiosity-cli",
            "import-workspace-definitions", "-s", url, "-t", apiToken,
            "--import-path", demo.WorkspaceDefinitionsPath, "--zip", "true");
    }
}
