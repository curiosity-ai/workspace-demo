namespace McpDemo.Cli.Commands;

/// <summary>
/// Uploads workspace definitions (endpoints + ChatAI tools) without building or
/// touching other components. Port of <c>scripts/upload-endpoints.sh</c>.
/// </summary>
internal static class UploadEndpointsCommand
{
    public static void Run()
    {
        var url = Repo.CuriosityUrl;
        var apiToken = Repo.Get("CURIOSITY_API_TOKEN");

        if (Repo.IsPlaceholder(apiToken))
            throw new CliException(
                $"Missing CURIOSITY_API_TOKEN. Set it in {Repo.RootDir}/.env\n" +
                $"See {Repo.RootDir}/docs/API-KEYS.md");

        Workspace.UploadDefinitions(url, apiToken!, DemoManifest.Load());
        Out.Info("Done. Workspace definitions uploaded.");
    }
}
