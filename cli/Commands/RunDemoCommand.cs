using System.Threading.Tasks;

namespace McpDemo.Cli.Commands;

/// <summary>
/// Full deploy: run the data connector, build the front-end, then upload the
/// front-end and workspace definitions. Port of <c>scripts/run-demo.sh</c>.
/// </summary>
internal static class RunDemoCommand
{
    public static async Task RunAsync()
    {
        Out.Info("Starting Curiosity Workspace Starter...");

        var url = Repo.CuriosityUrl;
        var apiToken = Repo.Get("CURIOSITY_API_TOKEN");
        var interfaceToken = Repo.Get("INTERFACE_UPLOAD_TOKEN");

        Proc.Require("dotnet", "Install .NET SDK 10+ from: https://dotnet.microsoft.com/download");
        Proc.Require("h5", "Install h5 compiler: dotnet tool install --global h5-compiler");

        if (Repo.IsPlaceholder(apiToken))
            throw new CliException(
                $"Missing CURIOSITY_API_TOKEN. Set it in {Repo.RootDir}/.env\n" +
                $"See {Repo.RootDir}/docs/API-KEYS.md");

        if (!await Workspace.IsReachableAsync(url))
            throw new CliException(
                $"Workspace is not reachable at {url}\n" +
                "Run `dotnet run --project cli/McpDemo.Cli.csproj -- init-workspace` first.");

        var projectName = Repo.DetectProjectName();

        Workspace.RunDataConnector(projectName);
        Workspace.BuildFrontEnd(projectName);

        if (!Repo.IsPlaceholder(interfaceToken))
        {
            Workspace.UploadFrontEnd(url, interfaceToken!);
        }
        else
        {
            Out.Skip("front-end upload (INTERFACE_UPLOAD_TOKEN not set).");
            Out.Info($"You can upload manually from: {Workspace.FrontEndOutput()}");
        }

        // API token is validated above, so definitions always upload here.
        Workspace.UploadDefinitions(url, apiToken!);

        Out.Info("Done. Workspace starter is ready.");
    }
}
