using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace McpDemo.Cli;

/// <summary>
/// Shared workspace operations reused across commands: HTTP readiness probe,
/// building/running the .NET projects, and the two curiosity-cli uploads.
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

    public static string FrontEndProject(string projectName) =>
        Path.Combine(Repo.RootDir, "custom-front-end", $"{projectName}.FrontEnd.csproj");

    public static string DataConnectorProject(string projectName) =>
        Path.Combine(Repo.RootDir, "data-connector", $"{projectName}.DataConnector.csproj");

    public static string FrontEndOutput() =>
        Path.Combine(Repo.RootDir, "custom-front-end", "bin", "Release", "netstandard2.0", "h5");

    public static string WorkspaceDefinitionsPath() =>
        Path.Combine(Repo.RootDir, "workspace-definitions");

    public static void RunDataConnector(string projectName)
    {
        Out.Step("Running data connector...");
        Proc.Run("dotnet", "run", "--project", DataConnectorProject(projectName));
    }

    public static void BuildFrontEnd(string projectName)
    {
        Out.Step("Building front-end...");
        Proc.Run("dotnet", "build", FrontEndProject(projectName), "-c", "Release");
    }

    public static void UploadFrontEnd(string url, string interfaceToken)
    {
        Proc.Require("curiosity-cli", CuriosityCliHint);
        Out.Step($"Uploading front-end to {url} ...");
        Proc.Run("curiosity-cli",
            "upload-front-end", "-s", url, "-t", interfaceToken, "-p", FrontEndOutput());
    }

    public static void UploadDefinitions(string url, string apiToken)
    {
        Proc.Require("curiosity-cli", CuriosityCliHint);
        Out.Step("Uploading workspace definitions (endpoints + chat-ai-tools)...");
        Proc.Run("curiosity-cli",
            "import-workspace-definitions", "-s", url, "-t", apiToken,
            "--import-path", WorkspaceDefinitionsPath(), "--zip", "true");
    }
}
