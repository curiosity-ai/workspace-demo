# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

This is a starter template for building a **Curiosity Workspace** application. It contains four independently-built components that together form a full data-to-UI pipeline:

- **`data-connector/`** — .NET 10 console app using `Curiosity.Library` that pushes schema + data into the workspace graph database
- **`custom-front-end/`** — C# SPA compiled to JavaScript via the `h5` compiler (targets netstandard2.0, C# 7.2)
- **`workspace-definitions/`** — C# script files (`.cs`) for endpoints and ChatAI tools, uploaded to and executed inside the workspace runtime
- **`generator/`** — Code generator that reads `generator.json` and produces boilerplate for all components

The workspace itself runs as a Docker container (Docker image: `curiosityai/curiosity`). On Windows, it can also be installed natively via the Curiosity website installer.

The project supports **macOS**, **Linux**, and **Windows**. All shell scripts have both `.sh` (bash) and `.ps1` (PowerShell) variants.

## UIcons — Icon Names

**Never guess UIcons values.** The h5/Tesserae compiler will fail with a hard error if an icon name does not exist in the enum.

The full list of **4,906 valid names** is in `docs/UIcons.txt` (one per line, alphabetically sorted).

Before picking any icon, search it:
```bash
grep -i "your-keyword" docs/UIcons.txt
```
Pick an exact match from the output. Safe fallbacks that always exist: `Document`, `ObjFile`, `Layers`, `TriangleWarning`.

## Commands

### Full deploy (recommended)

```bash
docker compose up -d workspace       # start workspace
cp .env.example .env                 # configure tokens
./scripts/run-demo.sh                # connector + build + upload everything
```

### Running components individually

```bash
# Generate boilerplate from generator.json
dotnet run --project generator/Generator.csproj

# Run the data connector (push schema + seed data)
dotnet run --project data-connector/McpDemo.DataConnector.csproj

# Build the front-end (output: custom-front-end/bin/Release/netstandard2.0/h5/)
dotnet build custom-front-end/McpDemo.FrontEnd.csproj -c Release

# Upload front-end
curiosity-cli upload-front-end -s <workspace-url> -t <interface-token> -p <path-to-h5-folder>

# Upload endpoints and ChatAI tools
curiosity-cli import-workspace-definitions -s <workspace-url> -t <api-token> --import-path workspace-definitions --zip true

# Wipe all domain nodes
dotnet run --project workspace-cleaner/McpDemo.WorkspaceCleaner.csproj

# Run generator tests
dotnet test generator-tests/Generator.Tests.csproj
```

### Scripts

| Script | What it does |
|---|---|
| `scripts/init-workspace.sh` / `.ps1` | Start local workspace Docker container |
| `scripts/run-demo.sh` / `.ps1` | Full deploy: connector → build → upload front-end → upload endpoints → upload tools |
| `scripts/upload-front-end.sh` / `.ps1` | Build + upload front-end and workspace definitions (no data connector) |
| `scripts/upload-endpoints.sh` / `.ps1` | Upload only workspace definitions (endpoints + ChatAI tools) |
| `scripts/init-project.sh` / `.ps1` | Rename the project (updates .sln, .csproj, namespaces) |

### Docker Compose

```bash
docker compose up -d workspace                                   # start workspace
docker compose run --rm runner ./scripts/run-demo.sh             # full deploy
docker compose run --rm --profile upload-front-end upload-front-end   # front-end only
docker compose run --rm --profile upload-endpoints upload-endpoints   # endpoints only
```

## Architecture

### Data Connector

Per-node schema files in `data-connector/src/nodes/` define the graph data model using `[Node]`, `[Key]`, and `[Property]` attributes:

```csharp
[Node]
public class DemoItem {
    [Key] public string Id { get; set; }
    [Property] public string Title { get; set; }
}
```

`Program.cs` connects via `Graph.Connect(url, token, connectorName)`, registers schemas, adds nodes, creates links, and commits.

### Front-End

The front-end uses the **h5 compiler** to transpile C# to JavaScript. It is limited to **C# 7.2** and targets `netstandard2.0`.

`custom-front-end/src/Schema.cs` contains the `N` class (node field constants) and `E` class (edge constants). Per-node constants are in `src/nodes/`.

Required `using` statements:
```csharp
using Tesserae;
using static Tesserae.UI;
using Mosaik;
using Mosaik.Components;
using Mosaik.Schema;
using Mosaik.Views;
using static Mosaik.UI;
using H5;
using static H5.Core.dom;
using Node = Mosaik.Schema.Node;
```

Views implement `IComponent`. Renderers implement `INodeRenderer` + `INodeTableRenderer` (auto-discovered by Mosaik).

### Workspace Definitions

Scripts in `workspace-definitions/` are uploaded to the workspace runtime:

- **`code/endpoints/`** — REST endpoints with `[endpoint: ...]` header attributes
- **`code/chat-ai-tools/`** — ChatAI tools with `[tools: ...]` header attributes

Global scope in endpoints: `Graph`, `Q()`, `Body`, `CurrentUser`, `CancellationToken`, `Logger`, `ChatAI`.

### Generator

`generator/` reads `generator.json` and produces:

**Always regenerated** (orchestrator files):
- `data-connector/src/Schema.cs`, `SeedData.cs`, `Program.cs`
- `custom-front-end/src/Schema.cs`, `HomeView.cs`, `App.cs`

**Per-node** (respects `overwrite` flag):
- `data-connector/src/nodes/{Node}.cs`, `seed/{Node}Seed.cs`
- `custom-front-end/src/nodes/{Node}.cs`, `{Nodes}View.cs`, `Views/{Node}Renderer.cs`

Key config fields on nodes: `generatePreview` (bool, default true), `color`, `icon`, `sidebar`, `displayName`.

### Schema Consistency Rule

When adding or removing a field, update **all three places**:
1. `data-connector/src/nodes/<NodeType>.cs` — add `[Property]`
2. `data-connector/src/Program.cs` (the mapping in `UploadDataAsync`)
3. `custom-front-end/src/nodes/<NodeType>.cs` — add a `const string` for the field name

## Customizing the Starter

`docs/REPLACE-MAP.md` lists the exact files to replace when building a domain-specific app. `docs/GENERATOR-INPUTS.md` describes the inputs needed to generate a full custom project from this template.

## Environment Variables (`.env`)

| Variable | Required | Purpose |
|---|---|---|
| `CURIOSITY_URL` | No (default: `http://localhost:8080/`) | Workspace URL |
| `CURIOSITY_API_TOKEN` | Yes | Data connector + endpoint/tool uploads |
| `INTERFACE_UPLOAD_TOKEN` | Recommended | Front-end upload |
| `OPENAI_API_KEY` | No | Only if workspace AI provider requires it |

## Front-End Cross-Platform Notes

- In C# code, use `Path.Combine` for file paths.
- In `.csproj` `<Exec>` tasks, use forward slashes (`/`) not backslashes.
- Use `ContinueOnError="true"` on upload targets to allow builds to succeed when workspace is unreachable.
