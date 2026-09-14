using System;
using System.CommandLine;
using System.Threading;
using System.Threading.Tasks;
using McpDemo.Cli;
using McpDemo.Cli.Commands;

// Load .env from the repo root so every command sees CURIOSITY_URL, the sign-in
// credentials, etc. (mirrors the `source .env` step the shell scripts performed). The
// MSK_*_TOKEN values are optional overrides: when one is absent, the CLI signs in to the
// workspace (POST /api/login/create) and issues that surface's token itself.
Repo.LoadDotEnv();

var root = new RootCommand(
    "Curiosity Workspace CLI — setup and deploy a workspace from the command line.");

// --source <dir> : the demo folder to operate on (holds demo.json, connector,
// front-end, workspace-definitions). Defaults to the DEMO_DIR env var, else this repo.
var sourceOption = new Option<string?>("--source", "-s")
{
    Description = "Demo folder to deploy (contains demo.json). Defaults to $DEMO_DIR or this repo.",
    Recursive = true,
};
root.Options.Add(sourceOption);

// --backend <docker|native> : how to start the workspace when it isn't already running.
// Defaults to the CURIOSITY_BACKEND env var, else docker.
var backendOption = new Option<string?>("--backend", "-b")
{
    Description = "Workspace backend to start when none is running: docker (default) or native.",
    Recursive = true,
};
root.Options.Add(backendOption);

// init-project [name]
var nameArgument = new Argument<string?>("name")
{
    Description = "New project name (PascalCase, e.g. AcmeMedDB). Prompts if omitted.",
    Arity = ArgumentArity.ZeroOrOne,
};
var initProject = new Command("init-project", "Rename the template to your project name.");
initProject.Arguments.Add(nameArgument);
initProject.SetAction(parseResult =>
{
    ApplySource(parseResult);
    return Guard(() => InitProjectCommand.Run(parseResult.GetValue(nameArgument)));
});
root.Subcommands.Add(initProject);

// init-workspace
var initWorkspace = new Command(
    "init-workspace", "Start or verify the local Curiosity Workspace Docker container.");
initWorkspace.SetAction((parseResult, ct) => { ApplySource(parseResult); return GuardAsync(InitWorkspaceCommand.RunAsync); });
root.Subcommands.Add(initWorkspace);

// login
var saveOption = new Option<bool>("--save")
{
    Description = "Write the issued tokens into the repo-root .env instead of only printing them.",
};
var login = new Command(
    "login", "Sign in to the workspace and issue one bearer token per surface.");
login.Options.Add(saveOption);
login.SetAction((parseResult, ct) =>
{
    ApplySource(parseResult);
    var save = parseResult.GetValue(saveOption);
    return GuardAsync(() => LoginCommand.RunAsync(save));
});
root.Subcommands.Add(login);

// run-demo (alias: deploy)
var runDemo = new Command(
    "run-demo", "Full deploy: data connector -> build front-end -> upload front-end + definitions -> configure.");
runDemo.Aliases.Add("deploy");
runDemo.SetAction((parseResult, ct) => { ApplySource(parseResult); return GuardAsync(RunDemoCommand.RunAsync); });
root.Subcommands.Add(runDemo);

// upload-front-end
var uploadFrontEnd = new Command(
    "upload-front-end", "Build and upload the front-end, then the workspace definitions.");
uploadFrontEnd.SetAction((parseResult, ct) => { ApplySource(parseResult); return GuardAsync(UploadFrontEndCommand.RunAsync); });
root.Subcommands.Add(uploadFrontEnd);

// upload-endpoints
var uploadEndpoints = new Command(
    "upload-endpoints", "Upload only the workspace definitions (endpoints + config + NLP + search).");
uploadEndpoints.SetAction((parseResult, ct) => { ApplySource(parseResult); return GuardAsync(UploadEndpointsCommand.RunAsync); });
root.Subcommands.Add(uploadEndpoints);

// configure
var configure = new Command(
    "configure", "Apply workspace-config.json (synonyms / language / reparse) via existing admin endpoints.");
configure.SetAction((parseResult, ct) => { ApplySource(parseResult); return GuardAsync(ConfigureCommand.RunAsync); });
root.Subcommands.Add(configure);

return await root.Parse(args).InvokeAsync();

// Apply the global options (--source, --backend) before a command runs.
void ApplySource(System.CommandLine.ParseResult parseResult)
{
    Repo.SetSourceDir(parseResult.GetValue(sourceOption));
    Repo.SetBackend(parseResult.GetValue(backendOption));
}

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
