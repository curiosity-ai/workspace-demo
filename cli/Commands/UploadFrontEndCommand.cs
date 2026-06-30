namespace McpDemo.Cli.Commands;

/// <summary>
/// Builds and uploads the custom front-end (then the workspace definitions, if a
/// usable API token is present) without touching the data connector. Port of
/// <c>scripts/upload-front-end.sh</c>.
/// </summary>
internal static class UploadFrontEndCommand
{
    public static void Run()
    {
        var url = Repo.CuriosityUrl;
        var interfaceToken = Repo.Get("INTERFACE_UPLOAD_TOKEN");
        var apiToken = Repo.Get("CURIOSITY_API_TOKEN");

        Proc.Require("dotnet", "Install .NET SDK 10+ from: https://dotnet.microsoft.com/download");

        if (Repo.IsPlaceholder(interfaceToken))
            throw new CliException(
                $"Missing INTERFACE_UPLOAD_TOKEN. Set it in {Repo.RootDir}/.env\n" +
                "Generate one in the workspace admin UI: Settings > Tokens > New > Interface Upload");

        var projectName = Repo.DetectProjectName();

        Workspace.BuildFrontEnd(projectName);
        Workspace.UploadFrontEnd(url, interfaceToken!);
        Out.Info("Done. Front-end uploaded.");

        if (!Repo.IsPlaceholder(apiToken))
            Workspace.UploadDefinitions(url, apiToken!);
        else
            Out.Skip("workspace definitions upload (CURIOSITY_API_TOKEN not set).");
    }
}
