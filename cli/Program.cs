using System;
using System.CommandLine;
using System.Threading;
using System.Threading.Tasks;
using McpDemo.Cli;
using McpDemo.Cli.Commands;

// Load .env from the repo root so every command sees CURIOSITY_URL, tokens, etc.
// (mirrors the `source .env` step the shell scripts performed), then promote any
// deployment-pinned tokens (MSK_*) so commands can deploy without a UI-minted token.
Repo.LoadDotEnv();
Repo.ResolveTokens();

var root = new RootCommand(
    "Curiosity Workspace CLI — setup and deploy a workspace from the command line.");

// init-project [name]
var nameArgument = new Argument<string?>("name")
{
    Description = "New project name (PascalCase, e.g. AcmeMedDB). Prompts if omitted.",
    Arity = ArgumentArity.ZeroOrOne,
};
var initProject = new Command("init-project", "Rename the template to your project name.");
initProject.Arguments.Add(nameArgument);
initProject.SetAction(parseResult => Guard(() => InitProjectCommand.Run(parseResult.GetValue(nameArgument))));
root.Subcommands.Add(initProject);

// init-workspace
var initWorkspace = new Command(
    "init-workspace", "Start or verify the local Curiosity Workspace Docker container.");
initWorkspace.SetAction((_, ct) => GuardAsync(InitWorkspaceCommand.RunAsync));
root.Subcommands.Add(initWorkspace);

// run-demo (alias: deploy)
var runDemo = new Command(
    "run-demo", "Full deploy: data connector -> build front-end -> upload front-end + definitions.");
runDemo.Aliases.Add("deploy");
runDemo.SetAction((_, ct) => GuardAsync(RunDemoCommand.RunAsync));
root.Subcommands.Add(runDemo);

// upload-front-end
var uploadFrontEnd = new Command(
    "upload-front-end", "Build and upload the front-end (and definitions if an API token is set).");
uploadFrontEnd.SetAction(_ => Guard(UploadFrontEndCommand.Run));
root.Subcommands.Add(uploadFrontEnd);

// upload-endpoints
var uploadEndpoints = new Command(
    "upload-endpoints", "Upload only the workspace definitions (endpoints + ChatAI tools).");
uploadEndpoints.SetAction(_ => Guard(UploadEndpointsCommand.Run));
root.Subcommands.Add(uploadEndpoints);

return await root.Parse(args).InvokeAsync();

// ── Error handling ──────────────────────────────────────────────────────────
// Expected, user-facing failures (CliException) print their message and exit 1
// instead of dumping a stack trace.

static int Guard(Action body)
{
    try
    {
        body();
        return 0;
    }
    catch (CliException ex)
    {
        Out.Error(ex.Message);
        return 1;
    }
}

static async Task<int> GuardAsync(Func<Task> body)
{
    try
    {
        await body();
        return 0;
    }
    catch (CliException ex)
    {
        Out.Error(ex.Message);
        return 1;
    }
}
