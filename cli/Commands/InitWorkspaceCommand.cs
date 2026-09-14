using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace McpDemo.Cli.Commands;

/// <summary>
/// Starts (or verifies) a local Curiosity Workspace and waits for it to answer HTTP.
/// Uses the selected backend (docker by default, or native via <c>--backend native</c>).
/// </summary>
internal static class InitWorkspaceCommand
{
    public static async Task RunAsync()
    {
        // Start via the selected backend (docker reuses EnsureAsync below; native runs
        // the demo's workspace project). The manifest supplies the native project path.
        await WorkspaceLauncher.EnsureRunningAsync(DemoManifest.Load());
        PrintNextSteps(Repo.CuriosityUrl);
    }

    /// <summary>
    /// Starts (or verifies) the local Docker workspace and waits until it answers HTTP.
    /// Shared by the <c>init-workspace</c> command and the docker workspace backend, so
    /// <c>run-demo</c> can bring the workspace up before deploying.
    /// </summary>
    public static async Task EnsureAsync()
    {
        var url = Repo.CuriosityUrl;
        var containerName = Repo.Get("CURIOSITY_CONTAINER_NAME", "curiosity-init");
        var storageDir = Repo.Get("CURIOSITY_STORAGE_DIR", Path.Combine(Repo.RootDir, "storage"));
        var image = Repo.Get("CURIOSITY_IMAGE", "curiosityai/curiosity");
        var timeoutSeconds = ParsePositiveInt(Repo.Get("CURIOSITY_STARTUP_TIMEOUT_SECONDS", "600"), 600);

        Proc.Require("docker", "Install Docker Desktop and ensure docker is running.");

        Out.Info($"Checking workspace availability at {url}");
        if (await Workspace.IsReachableAsync(url))
        {
            Out.Info("Workspace is already responding.");
            return;
        }

        Out.Info("Workspace is not responding. Starting local Docker workspace...");
        StartOrCreateContainer(containerName, storageDir, image);

        Out.Info($"Waiting for workspace to become ready (timeout: {timeoutSeconds}s)...");
        var ready = await Workspace.WaitUntilReachableAsync(
            url, timeoutSeconds,
            isAlive: () => !(ContainerExists(containerName) && !ContainerRunning(containerName)));

        if (!ready)
        {
            if (ContainerExists(containerName) && !ContainerRunning(containerName))
            {
                Out.Error($"Container {containerName} stopped before workspace became ready.");
                Out.Error("Recent container logs:");
                Proc.Capture("docker", "logs", "--tail", "60", containerName);
                throw new CliException("Workspace container stopped during startup.");
            }
            throw new CliException($"Workspace did not become reachable in time at {url}.");
        }
    }

    private static void StartOrCreateContainer(string containerName, string storageDir, string image)
    {
        Directory.CreateDirectory(storageDir);

        if (ContainerExists(containerName))
        {
            if (!ContainerRunning(containerName))
            {
                Out.Info($"Starting existing container ({containerName})...");
                Proc.Run("docker", "start", containerName);
            }
            else
            {
                Out.Info($"Container ({containerName}) is already running.");
            }
        }
        else
        {
            Out.Info($"Creating and starting container ({containerName})...");
            var runArgs = new List<string>
            {
                "run", "-d",
                "--name", containerName,
                "-p", "8080:8080",
                "-v", $"{storageDir}:/data/",
                "-e", "storage=/data/curiosity",
            };
            // Nothing token-related is passed to the container: the CLI signs in to the
            // workspace afterwards (POST /api/login/create) and issues the tokens it needs.
            runArgs.Add(image);
            Proc.Run("docker", runArgs, workingDir: null);
        }
    }

    private static bool ContainerExists(string containerName)
    {
        var (_, output) = Proc.Capture("docker", "ps", "-a", "--format", "{{.Names}}");
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Trim() == containerName)
                return true;
        }
        return false;
    }

    private static bool ContainerRunning(string containerName)
    {
        var (exit, output) = Proc.Capture("docker", "inspect", "-f", "{{.State.Running}}", containerName);
        return exit == 0 && output.Trim() == "true";
    }

    private static int ParsePositiveInt(string value, int fallback)
        => int.TryParse(value, out var parsed) && parsed > 0 ? parsed : fallback;

    private static void PrintNextSteps(string url)
    {
        Out.Info($"""

            Workspace is running at: {url}

            Next steps:
            1. If .env does not exist, create it:
               cp .env.example .env
            2. Run the full deploy:
               dotnet run --project cli/McpDemo.Cli.csproj -- run-demo

            The deploy signs in to the workspace (POST /api/login/create) and issues the
            tokens it needs, so nothing has to be pasted into .env. A fresh workspace uses
            admin/admin; set CURIOSITY_USERNAME / CURIOSITY_PASSWORD in .env once you
            change that, or set the MSK_*_TOKEN values to use tokens from the admin UI.

            Token guide: {Path.Combine(Repo.RootDir, "docs", "API-KEYS.md")}
            """);
    }
}
