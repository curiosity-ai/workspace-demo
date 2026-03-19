# Replace Map

Use this map when adapting the starter for a different domain.

## Recommended: Use the generator

The fastest way is to edit `generator.json` with your data model and run:
```bash
dotnet run --project generator/Generator.csproj
```

This regenerates schema, seed data, views, and renderers for all components. See [`GENERATOR-INPUTS.md`](GENERATOR-INPUTS.md) for config reference.

## Manual replacement guide

### 1. Data model (source of truth)

| File | What to change |
|---|---|
| `data-connector/src/nodes/*.cs` | Replace node classes (`[Node]`, `[Key]`, `[Property]`) |
| `data-connector/src/Schema.cs` | Edge constants are auto-generated; update if adding edges manually |

### 2. Seed / ingestion logic

| File | What to change |
|---|---|
| `data-connector/src/seed/*.cs` | Replace seed records and sample data |
| `data-connector/src/Program.cs` | Update `CreateSchemasAsync`, `UploadDataAsync`, `CreateLinksAsync` |

### 3. Front-end schema constants

| File | What to change |
|---|---|
| `custom-front-end/src/Schema.cs` | Edge constants (`E` class) — keep aligned with data-connector |
| `custom-front-end/src/nodes/*.cs` | Node field constants (`N` class) — keep aligned with data-connector |

### 4. Front-end views and renderers

| File | What to change |
|---|---|
| `custom-front-end/src/App.cs` | Routes, sidebar buttons, workspace name |
| `custom-front-end/src/HomeView.cs` | Home page search configuration |
| `custom-front-end/src/*View.cs` | Per-node list views |
| `custom-front-end/src/Views/*Renderer.cs` | Per-node detail renderers (tabs, overview, relationships) |

### 5. Workspace definitions

| File | What to change |
|---|---|
| `workspace-definitions/code/endpoints/*.cs` | Replace with your domain endpoints |
| `workspace-definitions/code/chat-ai-tools/*.cs` | Replace with your domain ChatAI tools (update UIDs, descriptions, queries) |

### 6. Search and NLP

| File | What to change |
|---|---|
| `search-configuration/INSTRUCTIONS.md` | Update node types and fields for FTS/AI search |
| `nlp-configuration/INSTRUCTIONS.md` | Update pipeline assignments for new text fields |

### 7. Workspace cleaner

| File | What to change |
|---|---|
| `workspace-cleaner/Program.cs` | Update `nodeTypes` array to match your schema |

## Schema consistency rule

When adding or removing a field, update **all three places**:
1. `data-connector/src/nodes/{Node}.cs` — the `[Property]` definition
2. `data-connector/src/Program.cs` — the mapping that sets the field
3. `custom-front-end/src/nodes/{Node}.cs` — the `const string` for the field name
