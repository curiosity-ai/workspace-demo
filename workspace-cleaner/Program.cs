using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Curiosity.Library;

LoadDotEnv();

var workspaceUrl  = Environment.GetEnvironmentVariable("CURIOSITY_URL")            ?? "http://localhost:8080/";
var apiToken      = Environment.GetEnvironmentVariable("MSK_LIBRARY_TOKEN");
var connectorName = Environment.GetEnvironmentVariable("CURIOSITY_CONNECTOR_NAME") ?? "Workspace Cleaner";

if (string.IsNullOrWhiteSpace(apiToken))
{
    Console.Error.WriteLine("Missing MSK_LIBRARY_TOKEN.");
    Console.Error.WriteLine("Create a .env file at the repo root (copy from .env.example), then run:");
    Console.Error.WriteLine("  dotnet run --project cli/McpDemo.Cli.csproj -- login --save");
    return;
}

Console.WriteLine($"Connecting to {workspaceUrl} ...");
using var graph = Graph.Connect(workspaceUrl, apiToken, connectorName);

// Update this array when you change the schema in generator.json.
// These are the Medicine Explorer domain node types. StatsSnapshot (the computed
// cache written by the Refresh Stats scheduled task) is intentionally left out —
// it is regenerated automatically and is not domain data.
string[] nodeTypes =
[
    "Medicine",
    "SideEffect",
    "Indication",
];

long totalDeleted = 0;

foreach (var nodeType in nodeTypes)
{
    Console.WriteLine($"Deleting {nodeType} nodes...");
    long deleted = await DeleteAllOfTypeAsync(graph, nodeType);
    Console.WriteLine($"  Deleted {deleted:n0} {nodeType} nodes.");
    totalDeleted += deleted;
}

Console.WriteLine($"Done. {totalDeleted:n0} nodes deleted total.");

// ── Helpers ───────────────────────────────────────────────────────────────────

static async Task<long> DeleteAllOfTypeAsync(Graph graph, string nodeType, int batchSize = 5_000)
{
    long deleted = 0;

    while (true)
    {
        var results = await graph.QueryAsync(q => q.StartAt(nodeType).Emit("Batch"));
        var nodes   = results.GetEmitted("Batch");

        if (nodes.Count == 0) break;

        int i = 0;
        foreach (var n in nodes)
        {
            graph.Delete(Node.FromUID(n.UID));
            if (++i % batchSize == 0)
                await graph.CommitPendingAsync();
        }
        await graph.CommitPendingAsync();

        deleted += nodes.Count;
        Console.WriteLine($"    ...{deleted:n0} deleted so far");

        // If fewer nodes came back than a full batch we got everything
        if (nodes.Count < batchSize) break;
    }

    return deleted;
}

// ── .env loader ───────────────────────────────────────────────────────────────

static void LoadDotEnv()
{
    var dir = Directory.GetCurrentDirectory();
    for (int i = 0; i < 4; i++)
    {
        var envFile = Path.Combine(dir, ".env");
        if (File.Exists(envFile))
        {
            foreach (var line in File.ReadAllLines(envFile))
            {
                var trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#")) continue;
                var eq = trimmed.IndexOf('=');
                if (eq < 0) continue;
                var key = trimmed.Substring(0, eq).Trim();
                var val = trimmed.Substring(eq + 1).Trim().Trim('"').Trim('\'');
                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
                    Environment.SetEnvironmentVariable(key, val);
            }
            Console.WriteLine($"Loaded .env from {envFile}");
            return;
        }
        var parent = Directory.GetParent(dir);
        if (parent == null) break;
        dir = parent.FullName;
    }
}
