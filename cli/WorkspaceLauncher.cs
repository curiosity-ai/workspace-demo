using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
/// Native backend — the workspace runs directly with <c>dotnet run</c> on its own project,
/// its data living in the project's own directory. This backend does <b>not</b> launch the
/// process itself: when the workspace isn't already answering on the port, it prints the
/// exact <c>dotnet run</c> command (with the environment the pinned tokens need) for the
/// user to run manually, then aborts. Once that process is up on the port, re-running the
/// CLI reuses it (the reachability check in <see cref="WorkspaceLauncher.EnsureRunningAsync"/>).
/// </summary>
internal sealed class NativeWorkspaceBackend : IWorkspaceBackend
{
    public string Name => "native (dotnet run)";

    public Task StartAsync(DemoManifest demo)
    {
        var project = demo.WorkspacePath
            ?? throw new CliException(
                "Native backend selected but no \"workspace\" project is set in demo.json.\n" +
                "Add a \"workspace\" field pointing at the workspace .csproj, or use the docker " +
                $"backend (--backend docker / {Repo.BackendVar}=docker).");

        if (!File.Exists(project))
            throw new CliException($"Workspace project not found: {project}");

        var url     = Repo.CuriosityUrl;
        var envFile = Path.Combine(Repo.RootDir, ".env");

        // The env vars the workspace process needs so the pinned tokens validate as signed
        // bearer tokens (no UI login). Referenced by name — sourcing .env exports the values,
        // so nothing secret is printed to the console.
        var envVars = new List<string>();
        if (!Repo.IsPlaceholder(Repo.Get(Repo.JwtKeyVar)))
            envVars.Add(Repo.JwtKeyVar);
        envVars.AddRange(Repo.PinnedTokens().Select(t => t.Name));

        var envPrefix = envVars.Count == 0
            ? string.Empty
            : string.Join(' ', envVars.Select(v => $"{v}=\"${v}\"")) + " ";

        Out.Step($"Workspace not running at {url}; the native backend does not start it for you.");
        Out.Info("Start it manually, wait until it answers, then re-run this command. To start it:");
        Out.Info(string.Empty);
        Out.Command($"set -a; source \"{envFile}\"; set +a");
        Out.Command($"{envPrefix}dotnet run --project \"{project}\"");
        Out.Info(string.Empty);

        throw new CliException(
            $"Native workspace must be started manually — run the command above, wait until {url} responds, then re-run.");
    }
}
