# Data Connector

The data connector pushes the graph schema and data into the workspace.

## Run

```bash
dotnet run --project data-connector/CuriosityWorkspaceInitializer.DataConnector.csproj
```

Requires `CURIOSITY_API_TOKEN` in `.env` and the workspace running at `CURIOSITY_URL`.

## Structure

```
data-connector/src/
├── Program.cs           # Entry point: connect → create schemas → upload data → create links
├── Schema.cs            # Orchestrator: partial classes + edge constants
├── SeedData.cs          # Orchestrator: partial class for seed records
├── nodes/               # Per-node schema classes ([Node], [Key], [Property])
└── seed/                # Per-node seed data records
```

## Key patterns

- **Schema registration**: `await graph.CreateNodeSchemaAsync<Nodes.DemoItem>()`
- **Node creation**: `graph.AddOrUpdate(new Nodes.DemoItem { ... })`
- **Edge creation**: `graph.Link(fromNode, toNode, Edges.HasDetails)`
- **Commit**: `await graph.CommitPendingAsync()` — always flush when done

## Regenerating with the generator

The `nodes/` and `seed/` files are generated from `generator.json`. Set `overwrite: false` on a node to prevent the generator from overwriting your customized files.
