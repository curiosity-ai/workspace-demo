using System.Threading.Tasks;

namespace McpDemo.Cli.Commands;

/// <summary>
/// Uploads workspace definitions (endpoints + ChatAI tools) without building or
/// touching other components. Port of <c>scripts/upload-endpoints.sh</c>.
/// </summary>
internal static class UploadEndpointsCommand
{
    public static async Task RunAsync()
    {
        var apiToken = await WorkspaceTokens.LibraryAsync();

        Workspace.UploadDefinitions(Repo.CuriosityUrl, apiToken, DemoManifest.Load());
        Out.Info("Done. Workspace definitions uploaded.");
    }
}
