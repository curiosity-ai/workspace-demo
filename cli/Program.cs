using System;
using System.Linq;
using System.Threading.Tasks;
using McpDemo.Cli;
using McpDemo.Cli.Commands;

// Load .env from the repo root so every command sees CURIOSITY_URL, tokens, etc.
// (mirrors the `source .env` step the shell scripts performed).
Repo.LoadDotEnv();

// Promote deployment-pinned tokens (MSK_*) into the standard token variables so
// commands and the connector subprocess can deploy without minting a UI token.
Repo.ResolveTokens();

var command = args.Length > 0 ? args[0].ToLowerInvariant() : "help";
var rest = args.Skip(1).ToArray();

try
{
    switch (command)
    {
        case "init-project":
            InitProjectCommand.Run(rest);
            break;

        case "init-workspace":
            await InitWorkspaceCommand.RunAsync();
            break;

        case "run-demo":
        case "deploy":
            await RunDemoCommand.RunAsync();
            break;

        case "upload-front-end":
            UploadFrontEndCommand.Run();
            break;

        case "upload-endpoints":
            UploadEndpointsCommand.Run();
            break;

        case "help":
        case "--help":
        case "-h":
            PrintHelp();
            break;

        default:
            Out.Error($"Unknown command: {command}");
            Out.Error("");
            PrintHelp();
            return 1;
    }
    return 0;
}
catch (CliException ex)
{
    Out.Error(ex.Message);
    return 1;
}

static void PrintHelp()
{
    Console.WriteLine("""
        Curiosity Workspace CLI

        Usage:
          dotnet run --project cli/McpDemo.Cli.csproj -- <command> [args]

        Commands:
          init-project [name]   Rename the template to your project name (prompts if no name given).
          init-workspace        Start or verify the local Curiosity Workspace Docker container.
          run-demo              Full deploy: data connector -> build front-end -> upload front-end + definitions.
                                (alias: deploy)
          upload-front-end      Build and upload the front-end (and definitions if an API token is set).
          upload-endpoints      Upload only the workspace definitions (endpoints + ChatAI tools).
          help                  Show this help.

        Configuration is read from environment variables and the repo-root .env file
        (CURIOSITY_URL, CURIOSITY_API_TOKEN, INTERFACE_UPLOAD_TOKEN, ...).
        """);
}
