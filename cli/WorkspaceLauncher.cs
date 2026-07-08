using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace McpDemo.Cli;

/// <summary>The backends that can bring a local workspace up when it isn't running.</summary>
internal enum WorkspaceBackend
{
    /// <summary>Run the workspace as a Docker container (default).</summary>
    Docker,

    /// <summary>Run the workspace directly with <c>dotnet run</c> on its project.</summary>
    Native,
}

/// <summary>A way to start a local workspace so a deploy can proceed against it.</summary>
internal interface IWorkspaceBackend
{
    /// <summary>Short human-readable name for log output.</summary>
    string Name { get; }

    /// <summary>Starts the workspace and returns once it answers HTTP (throws on failure).</summary>
    Task StartAsync(DemoManifest demo);
}

/// <summary>
/// Selects and drives a <see cref="IWorkspaceBackend"/> so <c>run-demo</c> can start the
/// workspace itself (passing the JWT key + pinned tokens) instead of failing when nothing
/// is running. The backend is chosen by <see cref="Repo.Backend"/> (<c>--backend</c> /
/// <c>CURIOSITY_BACKEND</c>), defaulting to docker.
/// </summary>
internal static class WorkspaceLauncher
{
    public static WorkspaceBackend ParseBackend(string value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "native" => WorkspaceBackend.Native,
            "docker" or "" or null => WorkspaceBackend.Docker,
            _ => throw new CliException(
                $"Unknown workspace backend '{value}'. Use 'docker' or 'native' " +
                $"(--backend / {Repo.BackendVar})."),
        };

    public static IWorkspaceBackend Resolve(WorkspaceBackend kind) => kind switch
    {
        WorkspaceBackend.Native => new NativeWorkspaceBackend(),
        _ => new DockerWorkspaceBackend(),
    };

    /// <summary>
    /// Ensures a workspace is reachable at <see cref="Repo.CuriosityUrl"/>, starting one
    /// via the selected backend when it isn't.
    /// </summary>
    public static async Task EnsureRunningAsync(DemoManifest demo)
    {
        var url = Repo.CuriosityUrl;
        if (await Workspace.IsReachableAsync(url))
        {
            Out.Info($"Workspace already running at {url}.");
            return;
        }

        var backend = Resolve(ParseBackend(Repo.Backend));
        Out.Info($"Workspace not reachable at {url}; starting it via the {backend.Name} backend...");
        await backend.StartAsync(demo);
    }
}

/// <summary>
/// Docker backend — reuses the existing <c>init-workspace</c> container logic (which
/// already passes <c>MSK_JWT_KEY</c> + the pinned tokens to the container).
/// </summary>
internal sealed class DockerWorkspaceBackend : IWorkspaceBackend
{
    public string Name => "docker";

    public Task StartAsync(DemoManifest demo) => Commands.InitWorkspaceCommand.EnsureAsync();
}

/// <summary>
/// Native backend — runs the workspace project directly with <c>dotnet run</c>, its data
/// living in the project's own directory ("directly in the source dir"). The JWT signing
/// key and any deployment-pinned tokens are set on the workspace process's environment
/// before launch, so it validates them as signed bearer tokens (no UI login needed).
/// </summary>
internal sealed class NativeWorkspaceBackend : IWorkspaceBackend
{
    public string Name => "native (dotnet run)";

    public async Task StartAsync(DemoManifest demo)
    {
        var project = demo.WorkspacePath
            ?? throw new CliException(
                "Native backend selected but no \"workspace\" project is set in demo.json.\n" +
                "Add a \"workspace\" field pointing at the workspace .csproj, or use the docker " +
                $"backend (--backend docker / {Repo.BackendVar}=docker).");

        if (!File.Exists(project))
            throw new CliException($"Workspace project not found: {project}");

        Proc.Require("dotnet", "Install .NET SDK 10+ from: https://dotnet.microsoft.com/download");

        var url = Repo.CuriosityUrl;
        var workingDir = Path.GetDirectoryName(project)!; // run the workspace in its own dir
        var logFile = Path.Combine(workingDir, "workspace-native.log");
        var timeoutSeconds = ParsePositiveInt(Repo.Get("CURIOSITY_STARTUP_TIMEOUT_SECONDS", "600"), 600);

        var env = BuildEnv();

        Out.Step($"Starting native workspace from {project}");
        Out.Info($"  working dir: {workingDir}");
        Out.Info($"  logs:        {logFile}");

        var process = Proc.StartDetached(
            "dotnet", new[] { "run", "--project", project }, workingDir, env, logFile);

        Out.Info($"Waiting for workspace to become ready (timeout: {timeoutSeconds}s)...");
        var ready = await Workspace.WaitUntilReachableAsync(
            url, timeoutSeconds, isAlive: () => !process.HasExited);

        if (!ready)
        {
            if (process.HasExited)
            {
                Out.Error($"Native workspace process exited early (code {process.ExitCode}) before becoming ready.");
                Workspace.DumpLogTail(logFile);
                throw new CliException("Workspace process stopped during startup.");
            }
            throw new CliException(
                $"Workspace did not become reachable in time at {url}. See {logFile}.");
        }

        Out.Info($"Native workspace is running at {url} (logs: {logFile}).");
    }

    /// <summary>
    /// The env vars the workspace process needs so the pinned tokens validate: the JWT
    /// signing key and each set token. Mirrors what the docker backend passes via <c>-e</c>.
    /// </summary>
    private static Dictionary<string, string> BuildEnv()
    {
        var env = new Dictionary<string, string>();

        var jwtKey = Repo.Get(Repo.JwtKeyVar);
        if (!Repo.IsPlaceholder(jwtKey))
        {
            Out.Info($"  passing {Repo.JwtKeyVar} for signed-token validation");
            env[Repo.JwtKeyVar] = jwtKey!;
        }

        foreach (var (name, value) in Repo.PinnedTokens())
        {
            Out.Info($"  pinning {name} for token-free access");
            env[name] = value;
        }

        return env;
    }

    private static int ParsePositiveInt(string value, int fallback)
        => int.TryParse(value, out var parsed) && parsed > 0 ? parsed : fallback;
}
