using System.Threading.Tasks;

namespace McpDemo.Cli.Commands;

/// <summary>
/// Full deploy: run the data connector, build the front-end, upload the front-end and
/// workspace definitions (endpoints + config + NLP + search bundle), then apply the
/// remaining workspace configuration (synonyms / language / reparse). All locations
/// come from the demo folder's <c>demo.json</c>, so the CLI can target any demo.
/// </summary>
internal static class RunDemoCommand
{
    public static async Task RunAsync()
    {
        var demo = DemoManifest.Load();
        Out.Info($"Starting Curiosity Workspace deploy for '{demo.Name}' (source: {Repo.SourceDir})...");

        var url = Repo.CuriosityUrl;

        Proc.Require("dotnet", "Install .NET SDK 10+ from: https://dotnet.microsoft.com/download");
        Proc.Require("h5", "Install h5 compiler: dotnet tool install --global h5-compiler");

        // Start the workspace ourselves if nothing is running. Backend selected by
        // --backend / CURIOSITY_BACKEND.
        await WorkspaceLauncher.EnsureRunningAsync(demo);

        // Tokens come from the workspace itself: sign in (POST /api/login/create) and
        // issue one per surface. MSK_*_TOKEN values set in .env are used as-is instead.
        var apiToken = await WorkspaceTokens.LibraryAsync();
        var interfaceToken = await WorkspaceTokens.InterfaceAsync();

        Workspace.RunDataConnector(demo);
        Workspace.BuildFrontEnd(demo);
        Workspace.UploadFrontEnd(url, interfaceToken, demo);
        Workspace.UploadDefinitions(url, apiToken, demo);

        // Apply the config the bundle can't (synonyms / language / reparse); no-op if absent.
        await ConfigureCommand.RunAsync(demo);

        Out.Info("Done. Workspace demo is ready.");
    }
}
