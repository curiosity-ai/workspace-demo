using System.Threading.Tasks;

namespace McpDemo.Cli.Commands;

/// <summary>
/// Builds and uploads the custom front-end, then the workspace definitions, without
/// touching the data connector. Port of <c>scripts/upload-front-end.sh</c>.
/// </summary>
internal static class UploadFrontEndCommand
{
    public static async Task RunAsync()
    {
        var url = Repo.CuriosityUrl;

        Proc.Require("dotnet", "Install .NET SDK 10+ from: https://dotnet.microsoft.com/download");

        var demo = DemoManifest.Load();

        var interfaceToken = await WorkspaceTokens.InterfaceAsync();
        var apiToken = await WorkspaceTokens.LibraryAsync();

        Workspace.BuildFrontEnd(demo);
        Workspace.UploadFrontEnd(url, interfaceToken, demo);
        Out.Info("Done. Front-end uploaded.");

        Workspace.UploadDefinitions(url, apiToken, demo);
    }
}
