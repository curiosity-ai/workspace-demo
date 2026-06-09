---
name: curiosity-data-connector
description: Use when building or editing a Curiosity data connector — a .NET console app that reads a source format (CSV, JSON, REST, SQL, S3, …) and ingests it into a Curiosity knowledge-graph workspace via the `Curiosity.Library` SDK. TRIGGER when a .cs file uses `using Curiosity.Library;` or `Graph.Connect(...)`; a csproj has `PackageReference Include="Curiosity.Library"`; classes are decorated with `[Node]` / `[Key]` / `[Property]` / `[Timestamp]`; code calls `graph.TryAdd`, `graph.Link`, `graph.AddOrUpdate`, `graph.CreateNodeSchemaAsync`, `graph.CommitPendingAsync`, or `graph.QueryAsync(q => q.StartAt(...))`; the project/folder is `data-connector` / `*.DataConnector` / under `recipes/connectors/`; or someone asks about ingesting CSV/JSON/SQL/etc into Curiosity, defining graph schemas, or running a connector against a workspace. SKIP for unrelated .NET projects and scrapers that don't talk to the graph.
---

# Building a Curiosity Data Connector

A data connector is a small **.NET 10 console app** that:

1. Connects to a workspace via `Graph.Connect(url, token, name)`.
2. Registers a **schema** (node types + edge names) on the graph.
3. **Ingests** rows from a source format → nodes (`graph.TryAdd` / `AddOrUpdate`)
   and edges (`graph.Link`).
4. Commits pending operations (`graph.CommitPendingAsync()`).
5. Optionally verifies counts/shape with a few `graph.QueryAsync(...)` calls.

In this starter the main connector is `data-connector/` (`McpDemo.DataConnector`,
the Medicine domain). A gallery of one-format-per-project samples lives under
`recipes/connectors/` (CSV, JSON, REST, SQL) — **prefer their conventions over
inventing new ones.** The `Curiosity.Library` SDK is the public API you call.

## Hard constraints

- **Target `net10.0`.** Modern C# is fine (records, nullable, switch expressions,
  top-level statements).
- **One project = one source format.** A CSV connector shouldn't also do JSON.
- **Deterministic keys.** Lift a real ID from the source or compute a stable hash.
  Random IDs (`Guid.NewGuid()`) duplicate the graph on every re-run.
- **`Curiosity.Library` is the only required NuGet.** Add format packages
  (`CsvHelper`, `Newtonsoft.Json`, `Npgsql`, `AWSSDK.S3`, …) per connector. Pin the
  **same `Curiosity.Library` version already used in this repo** (check an
  existing `*.csproj`) so the whole repo stays on one SDK.

## 1. Project structure

```
<Source>Sample/                         (or the repo's data-connector/)
├── <Source>Sample.csproj
├── data/                               # small sample input shipped with the project
└── src/
    ├── Program.cs                      # connect → register → ingest → commit → verify
    ├── Schema.cs                       # public static (partial) class Schema { Nodes; Edges; }
    ├── nodes/<Type>.cs                 # one partial-class file per node type (optional)
    └── ingestion/<Source>Loader.cs     # source-specific reader/parser
```

`Schema.cs` holds an `Edges` static class (edge-name constants) and a `Nodes`
class/partial that the per-type files fill in — splitting nodes across files keeps
diffs readable.

### csproj template
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <RootNamespace>McpDemo.DataConnector</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Curiosity.Library" Version="<match the repo>" />
    <!-- format-specific: CsvHelper, Newtonsoft.Json, Npgsql, AWSSDK.S3, … -->
  </ItemGroup>
</Project>
```

## 2. Schema definition

Plain C# classes with attributes from `Curiosity.Library`: `[Node]` (class — a
graph node type), `[Key]` (the unique identity property — exactly one),
`[Property]` (an indexed field), `[Timestamp]` (a `DateTimeOffset` for time
queries / sorting).

```csharp
using System;
using Curiosity.Library;

namespace McpDemo.DataConnector;

public static class Schema
{
    public static class Nodes
    {
        [Node] public class Medicine
        {
            [Key]      public string Id               { get; set; } = string.Empty;
            [Property] public string Name             { get; set; } = string.Empty;
            [Property] public string TherapeuticClass { get; set; } = string.Empty;
        }

        [Node] public class SideEffect { [Key] public string Name { get; set; } = string.Empty; }
        [Node] public class Indication { [Key] public string Name { get; set; } = string.Empty; }
    }

    public static class Edges
    {
        public const string HasSideEffect = nameof(HasSideEffect);
        public const string SideEffectOf  = nameof(SideEffectOf);
        public const string HasIndication = nameof(HasIndication);
        public const string IndicationOf  = nameof(IndicationOf);
        public const string HasSubstitute = nameof(HasSubstitute);
    }
}
```

### Conventions
- **Edges come in forward/reverse pairs** (`HasSideEffect` / `SideEffectOf`).
  Always pass both to `graph.Link(a, b, forward, reverse)` so traversal works in
  either direction.
- **`nameof(X)` for edge constants.**
- **Default string properties to `string.Empty`** when nullable is on.
- **Promote repeated categorical values to nodes.** A `TherapeuticClass` string
  repeated across rows is more useful as its own node linked by an edge — it
  enables faceting and traversal later.
- **Generate a key when none exists** — deterministically (slug/hash of stable
  fields), never randomly.

## 3. Program.cs — the canonical loop

Top-level statements: read env → connect → register → ingest → commit → verify.

```csharp
using System;
using System.IO;
using System.Linq;
using Curiosity.Library;
using Microsoft.Extensions.Logging;
using McpDemo.DataConnector;
using static McpDemo.DataConnector.Schema;

var workspaceUrl  = Environment.GetEnvironmentVariable("CURIOSITY_URL")            ?? "http://localhost:8080/";
var apiToken      = Environment.GetEnvironmentVariable("CURIOSITY_API_TOKEN");
var connectorName = Environment.GetEnvironmentVariable("CURIOSITY_CONNECTOR_NAME") ?? "Medicine Explorer";
var smoke         = Environment.GetEnvironmentVariable("RECIPE_SMOKE") == "1";

if (!smoke && string.IsNullOrWhiteSpace(apiToken))
{
    Console.Error.WriteLine("Missing CURIOSITY_API_TOKEN. Set RECIPE_SMOKE=1 to dry-run without a workspace.");
    return;
}

var loggerFactory = LoggerFactory.Create(b => b.AddConsole());
var logger        = loggerFactory.CreateLogger("Connector");

var rows = MedicineLoader.Load(FindFirstExisting("data/medicines.csv", "../data/medicines.csv")).ToList();
if (smoke) { foreach (var r in rows.Take(5)) Console.WriteLine($"[smoke] {r.Name}"); return; }

using var graph = Graph.Connect(workspaceUrl, apiToken!, connectorName).WithLoggingFactory(loggerFactory);
loggerFactory.AddProvider(graph.GetServerLoggingProvider());

await graph.CreateNodeSchemaAsync<Nodes.Medicine>();
await graph.CreateNodeSchemaAsync<Nodes.SideEffect>();
await graph.CreateNodeSchemaAsync<Nodes.Indication>();
await graph.CreateEdgeSchemaAsync(typeof(Edges));

foreach (var row in rows)
{
    var medicine = graph.AddOrUpdate(new Nodes.Medicine { Id = row.Id, Name = row.Name, TherapeuticClass = row.TherapeuticClass });
    foreach (var se in row.SideEffects)
    {
        var seNode = graph.TryAdd(new Nodes.SideEffect { Name = se });
        graph.Link(medicine, seNode, Edges.HasSideEffect, Edges.SideEffectOf);
    }
}
await graph.CommitPendingAsync();

foreach (var label in new[] { nameof(Nodes.Medicine), nameof(Nodes.SideEffect), nameof(Nodes.Indication) })
{
    var resp = await graph.QueryAsync(q => q.StartAt(label).EmitCount("C"));
    Console.WriteLine($"  {label}: {resp.GetEmittedCount("C")}");
}
```

## 4. Graph API — the moves you'll actually use

```csharp
// Insert if missing, return existing (matched by [Key]). Idempotent.
var seNode = graph.TryAdd(new Nodes.SideEffect { Name = "nausea" });

// Insert OR refresh properties on an existing node. Use when re-runs should update values.
var medicine = graph.AddOrUpdate(new Nodes.Medicine { Id = "augmentin-625-duo", Name = "Augmentin 625 Duo" });

// Reference an existing node by (type, key) without re-creating it.
graph.Link(medicine, Node.FromKey(nameof(Nodes.Medicine), "azithral-500"), Edges.HasSubstitute, Edges.HasSubstitute);

// Always link forward + reverse.
graph.Link(medicine, seNode, Edges.HasSideEffect, Edges.SideEffectOf);

// Replace edges of a type before re-linking a changeable field (status/category).
graph.UnlinkExcept(medicine, classNode, Edges.HasClass, Edges.ClassOf);
graph.Link(medicine, classNode, Edges.HasClass, Edges.ClassOf);

// Aliases — make a node findable by alternate names (search/NLP).
graph.AddAlias(medicine, Language.Any, "Augmentin", ignoreCase: false);

// Commit (flush queued ops). Dispose flushes too, but commit explicitly.
await graph.CommitPendingAsync();
```

For large inputs, commit periodically (`if (++batch % 1000 == 0) await
graph.CommitPendingAsync();`). `Parallel.ForEachAsync` is fine (`TryAdd`/`Link`
are thread-safe), but de-dupe shared keys with a `ConcurrentDictionary` so two
threads don't both `TryAdd` the same shared entity.

## 5. Verifying with queries

From a connector, `Q()` is not a global — query through the connected graph:
```csharp
var resp = await graph.QueryAsync(q => q.StartAt(nameof(Nodes.Medicine)).EmitCount("C"));
Console.WriteLine(resp.GetEmittedCount("C"));
```
For exploration, paste `Q()` snippets into the admin **Shell** — the full query
language is in the `curiosity-graph-queries` skill. Always ship 3–5 sample Shell
queries in the connector's README.

## 6. Environment-variable conventions

| Variable | Default | Purpose |
|---|---|---|
| `CURIOSITY_URL` | `http://localhost:8080/` | Workspace URL |
| `CURIOSITY_API_TOKEN` | — | **Required** (Manage → API integrations → Create API Token) |
| `CURIOSITY_CONNECTOR_NAME` | per-connector | Connector identity in the UI |
| `RECIPE_SMOKE` | unset | `1` = parse input only, skip graph commits (iterate on parsers offline) |
| `RECIPE_MAX_ROWS` / `_MAX_FILES` | `int.MaxValue` | Cap input for fast iteration |
| source-specific (`RECIPE_CSV_PATH`, `RECIPE_DB_CONN`, …) | — | Per-format overrides |

A `FindFirstExisting(params string[] candidates)` helper makes the connector
runnable from several working directories (repo root, project dir, `bin/`).

## 7. Smoke-test mode (for non-trivial parsers)

If the connector does meaningful parsing, expose `RECIPE_SMOKE=1` to run the
parser and print extracted fields **without** touching the graph — iterate on
extraction without burning workspace state.

## 8. Source-format quick-starts

- **CSV (`CsvHelper`):** `csv.GetRecords<MyRow>()`. Map mismatched columns with
  `[Name("header")]` — silent mismatches are the #1 cause of empty graphs.
- **JSON:** `JsonConvert.DeserializeObject<MyJson[]>(File.ReadAllText(path))` or
  `System.Text.Json`. Two-pass if there are forward references.
- **REST:** one static `HttpClient` + `System.Text.Json`; honour `Retry-After`,
  back off on `429`, page with cursors.
- **SQL (`Npgsql` / `Microsoft.Data.Sqlite` / `Microsoft.Data.SqlClient`):**
  `SELECT` only, read in keyset-paged batches — don't load the whole table.
- **S3 (`AWSSDK.S3`):** stream objects; never read entire large objects into
  memory in a loop.

(Each has a runnable project under `recipes/connectors/`.)

## 9. Schema-consistency rule (this repo)

When you add/remove a field on a node used by both the connector and the
front-end, update **all three** places or the UI/search silently misses it:

1. `data-connector/src/nodes/<Type>.cs` — add the `[Property]`.
2. `data-connector/src/Program.cs` — set the field in the mapping.
3. `custom-front-end/src/nodes/<Type>.cs` — add a `const string` for the field
   name (used by `N.<Type>.<Field>`).

## 10. Common pitfalls

- **Forgetting `await graph.CommitPendingAsync()`** — queued ops can be lost on an
  abnormal exit.
- **Random / non-deterministic keys** — re-runs duplicate the graph.
- **Silent CSV column mismatch** — add `[Name("…")]`; verify in smoke mode.
- **Over-fetching** — stream rows (`IEnumerable<T>`); don't load everything into a
  `List<>` for huge inputs.
- **One-directional `Link`** — always pass forward + reverse; reverse traversals
  break otherwise.
- **Linking before the target exists** — ensure ingestion order or use
  `Node.FromKey(type, key)` so the server resolves it later.
- **Skipping schema registration** — `CreateNodeSchemaAsync<T>()` must run before
  the first `TryAdd<T>`; `CreateEdgeSchemaAsync(typeof(Edges))` before the first
  `Link`.
- **Renaming a `[Key]`** — that's a *new* schema; clear existing nodes of that
  type first.

## 11. Reference

- **Runnable connector samples (read first):** `recipes/connectors/CsvSample`,
  `JsonSample`, `RestApiSample`, `SqlSample` — each with README + sample queries.
- **The main connector in this repo:** `data-connector/` (Medicine domain, with a
  custom CSV loader).
- **Query language for verification:** `curiosity-graph-queries` skill.
- **`Curiosity.Library`:** `Graph.Connect`, `TryAdd`, `AddOrUpdate`, `Link`,
  `AddAlias`, `CommitPendingAsync`, `CreateNodeSchemaAsync`,
  `CreateEdgeSchemaAsync`, `QueryAsync`; attributes `[Node]` / `[Key]` /
  `[Property]` / `[Timestamp]`.

When unsure: **read the recipes in `recipes/connectors/` first**, then the
`Curiosity.Library` IntelliSense. Almost every pattern you need is already there.
