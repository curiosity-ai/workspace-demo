using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace McpDemo.Cli.Commands;

/// <summary>
/// Starts (or verifies) the local Curiosity Workspace Docker container and waits
/// for it to answer HTTP. Port of <c>scripts/init-workspace.sh</c>.
/// </summary>
internal static class InitWorkspaceCommand
{
    public static async Task RunAsync()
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
        }
        else
        {
            Out.Info("Workspace is not responding. Starting local Docker workspace...");
            StartOrCreateContainer(containerName, storageDir, image);

            var maxAttempts = Math.Max(1, timeoutSeconds / 2);
            Out.Info($"Waiting for workspace to become ready (timeout: {timeoutSeconds}s)...");

            var ready = false;
            for (int i = 1; i <= maxAttempts; i++)
            {
                if (await Workspace.IsReachableAsync(url))
                {
                    ready = true;
                    break;
                }
                if (ContainerExists(containerName) && !ContainerRunning(containerName))
                {
                    Out.Error($"Container {containerName} stopped before workspace became ready.");
                    Out.Error("Recent container logs:");
                    Proc.Capture("docker", "logs", "--tail", "60", containerName);
                    throw new CliException("Workspace container stopped during startup.");
                }
                await Task.Delay(TimeSpan.FromSeconds(2));
            }

            if (!ready)
                throw new CliException($"Workspace did not become reachable in time at {url}.");
        }

        PrintNextSteps(url);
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
            // Pass the JWT signing key so the pinned tokens (minted with it) validate.
            var jwtKey = Repo.Get(Repo.JwtKeyVar);
            if (!Repo.IsPlaceholder(jwtKey))
            {
                Out.Info($"  passing {Repo.JwtKeyVar} for signed-token validation");
                runArgs.Add("-e");
                runArgs.Add($"{Repo.JwtKeyVar}={jwtKey}");
            }
            // Pass any deployment-pinned tokens so the workspace accepts them as valid
            // bearer tokens — no UI login needed to mint one. Each must be a genuine
            // signed JWT minted for its surface with MSK_JWT_KEY (the server validates
            // the signature); the key above must match the one used to mint them.
            foreach (var (name, value) in Repo.PinnedTokens())
            {
                Out.Info($"  pinning {name} for token-free access");
                runArgs.Add("-e");
                runArgs.Add($"{name}={value}");
            }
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
            1. Open the workspace in your browser and sign in (default: admin/admin for fresh local setup).
            2. Finish the initial workspace setup wizard.
            3. Generate tokens (mint with `curiosity-cli mint-token -k $MSK_JWT_KEY`, or in the admin UI):
               - Library token -> set MSK_LIBRARY_TOKEN in .env
               - Interface upload token (optional) -> set MSK_INTERFACE_TOKEN in .env
            4. If .env does not exist, create it:
               cp .env.example .env
            5. Run the full deploy:
               dotnet run --project cli/McpDemo.Cli.csproj -- run-demo

            Token guide: {Path.Combine(Repo.RootDir, "docs", "API-KEYS.md")}
            """);
    }
}
