using System.Text;
using System.Text.Json;
using CuriosityGenerator;

var configPath = "generator.json";
if (!File.Exists(configPath))
{
    Console.Error.WriteLine($"Error: '{configPath}' not found in {Directory.GetCurrentDirectory()}");
    Console.Error.WriteLine("Run from the repository root: dotnet run --project generator/Generator.csproj");
    return 1;
}

var jsonOpts = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    AllowTrailingCommas         = true,
    ReadCommentHandling         = JsonCommentHandling.Skip,
};

var cfg = JsonSerializer.Deserialize<GeneratorConfig>(await File.ReadAllTextAsync(configPath), jsonOpts)
          ?? throw new Exception("Failed to parse generator.json");

if (cfg.Nodes.Count == 0) { Console.Error.WriteLine("Error: No nodes defined in generator.json"); return 1; }

var ns      = Generator.ToIdentifier(cfg.ProjectName);
var primary = cfg.FrontEnd?.PrimaryNode is { Length: > 0 } p && cfg.Nodes.Any(n => n.Name == p)
              ? p
              : cfg.Nodes[0].Name;

Console.WriteLine($"Generating for '{cfg.ProjectName}' ({cfg.Nodes.Count} node type(s), {cfg.Edges.Count} edge type(s))...");
Console.WriteLine();

// Files that are always regenerated (thin orchestrators — safe to overwrite).
var alwaysWrite = new List<(string Path, string Content)>
{
    ("data-connector/src/Schema.cs",          Generator.ConnectorSchema(ns, cfg.Edges)),
    ("data-connector/src/SeedData.cs",        Generator.ConnectorSeedOrchestrator(ns)),
    ("data-connector/src/Program.cs",         Generator.ConnectorProgram(ns, cfg.WorkspaceName, cfg.Nodes, cfg.Edges)),
    ("custom-front-end/src/Schema.cs",        Generator.FrontEndSchema(ns, cfg.Edges)),
    ("custom-front-end/src/HomeView.cs",      Generator.HomeView(ns, cfg.Nodes, primary)),
    ("custom-front-end/src/App.cs",           Generator.App(ns, cfg.WorkspaceName, cfg.Nodes)),
};

// Per-node files — each node's `overwrite` flag controls whether existing files are replaced.
var perNodeWrite = cfg.Nodes.SelectMany((node, index) => new[]
{
    (Path: $"data-connector/src/nodes/{node.Name}.cs",          Content: Generator.ConnectorNodeSchema(ns, node, cfg.Edges, cfg.Nodes),                   Overwrite: node.Overwrite),
    (Path: $"data-connector/src/seed/{node.Name}Seed.cs",       Content: Generator.ConnectorNodeSeed(ns, node, cfg.Edges, cfg.Nodes),                     Overwrite: node.Overwrite),
    (Path: $"custom-front-end/src/nodes/{node.Name}.cs",        Content: Generator.FrontEndNodeSchema(ns, node),                                          Overwrite: node.Overwrite),
    (Path: $"custom-front-end/src/{Generator.Pluralise(node.Name)}View.cs",  Content: Generator.FrontEndListView(ns, node, index),                        Overwrite: node.Overwrite),
    (Path: $"custom-front-end/src/Views/{node.Name}Renderer.cs", Content: Generator.FrontEndRenderer(ns, node, index, cfg.Edges, cfg.Nodes),              Overwrite: node.Overwrite),
}).ToList();

var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

// Write orchestrator files (always).
foreach (var (path, content) in alwaysWrite)
{
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    await File.WriteAllTextAsync(path, content, utf8NoBom);
    Console.WriteLine($"  \u2713  {path}");
}

Console.WriteLine();

// Write per-node files (respect overwrite flag).
foreach (var (path, content, overwrite) in perNodeWrite)
{
    if (!overwrite && File.Exists(path))
    {
        Console.WriteLine($"  -  {path} (skipped \u2014 overwrite: false)");
        continue;
    }
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    await File.WriteAllTextAsync(path, content, utf8NoBom);
    Console.WriteLine($"  \u2713  {path}");
}

Console.WriteLine();
Console.WriteLine($"Done. {alwaysWrite.Count} orchestrator file(s) written, {perNodeWrite.Count} per-node file(s) processed.");
return 0;