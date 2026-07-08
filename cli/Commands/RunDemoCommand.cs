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
        var apiToken = Repo.Get(Repo.LibraryTokenVar);
        var interfaceToken = Repo.Get(Repo.InterfaceTokenVar);

        Proc.Require("dotnet", "Install .NET SDK 10+ from: https://dotnet.microsoft.com/download");
        Proc.Require("h5", "Install h5 compiler: dotnet tool install --global h5-compiler");

        if (Repo.IsPlaceholder(apiToken))
            throw new CliException(
                $"Missing {Repo.LibraryTokenVar}. Set it in {Repo.RootDir}/.env\n" +
                $"See {Repo.RootDir}/docs/API-KEYS.md");

        if (!await Workspace.IsReachableAsync(url))
            throw new CliException(
                $"Workspace is not reachable at {url}\n" +
                "Run `dotnet run --project cli/McpDemo.Cli.csproj -- init-workspace` first.");

        Workspace.RunDataConnector(demo);
        Workspace.BuildFrontEnd(demo);

        if (!Repo.IsPlaceholder(interfaceToken))
        {
            Workspace.UploadFrontEnd(url, interfaceToken!, demo);
        }
        else
        {
            Out.Skip($"front-end upload ({Repo.InterfaceTokenVar} not set).");
            Out.Info($"You can upload manually from: {demo.FrontEndOutputPath}");
        }

        // API token is validated above, so definitions always upload here.
        Workspace.UploadDefinitions(url, apiToken!, demo);

        // Apply the config the bundle can't (synonyms / language / reparse); no-op if absent.
        await ConfigureCommand.RunAsync(demo);

        Out.Info("Done. Workspace demo is ready.");
    }
}
