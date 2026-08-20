# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

This is a starter template for building a **Curiosity Workspace** application. It contains four independently-built components that together form a full data-to-UI pipeline:

- **`data-connector/`** — .NET 10 console app using `Curiosity.Library` that pushes schema + data into the workspace graph database
- **`custom-front-end/`** — C# SPA compiled to JavaScript via the `h5` compiler (targets netstandard2.0, C# 7.2)
- **`workspace-definitions/`** — C# script files (`.cs`) for endpoints, scheduled tasks, and ChatAI tools, uploaded to and executed inside the workspace runtime
- **`generator/`** — Code generator that reads `generator.json` and produces boilerplate for all components

The workspace itself runs as a Docker container (Docker image: `curiosityai/curiosity`). On Windows, it can also be installed natively via the Curiosity website installer.

The project supports **macOS**, **Linux**, and **Windows**. Setup and deploy tasks run through a single cross-platform C# CLI (`cli/McpDemo.Cli.csproj`) — the same `dotnet run ... -- <command>` invocation on every OS.

## AI Skills (use these first)

Deep, per-surface references for building this workspace live in
[`.claude/skills/`](.claude/skills/). Claude Code loads the relevant one
automatically when a task matches its description; you can also open them directly.
When the task touches one of these areas, **lean on the matching skill** rather
than re-deriving the platform's conventions:

| Skill | Use it for |
|---|---|
| `curiosity-data-connector` | Ingesting data into the graph with `Curiosity.Library` (`data-connector/`). |
| `curiosity-frontend` | The h5/Tesserae/Mosaik SPA — renderers, views, components (`custom-front-end/`). |
| `curiosity-endpoints` | REST business logic (`workspace-definitions/code/endpoints/`). |
| `curiosity-scheduled-tasks` | Cron jobs + the precompute→snapshot→read pattern (`workspace-definitions/code/scheduled-tasks/`). |
| `curiosity-chat-ai-tools` | Tools the in-product LLM can call (`workspace-definitions/code/chat-ai-tools/`). |
| `curiosity-graph-queries` | The `Q()` Query Interface used by all of the above. |

Runnable counterparts to the skills live in [`recipes/`](recipes/) — `connectors/`
(CSV/JSON/REST/SQL) and `frontend/` (a 10-recipe h5 gallery). See
`.claude/skills/README.md` for the map.

## UIcons — Icon Names

**Never guess UIcons values.** The h5/Tesserae compiler will fail with a hard error if an icon name does not exist in the enum.

The full list of **5,372 valid names** is in `docs/UIcons.txt` (one per line, alphabetically sorted).

Before picking any icon, search it:
```bash
grep -i "your-keyword" docs/UIcons.txt
```
Pick an exact match from the output. Safe fallbacks that always exist: `Document`, `ObjFile`, `Layers`, `TriangleWarning`.

## Commands

### Full deploy (recommended)

```bash
cp .env.example .env                                        # configure tokens
dotnet run --project cli/McpDemo.Cli.csproj -- run-demo     # starts workspace + connector + build + upload everything
```

`run-demo` **starts the workspace itself** when none is reachable (so the JWT key +
pinned tokens get set on it at launch), then deploys. Choose how it starts with
`--backend docker` (default) or `--backend native` — see [Workspace backend](#workspace-backend-docker--native).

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

### CLI (`cli/McpDemo.Cli.csproj`)

A single cross-platform C# CLI replaces the old shell/PowerShell scripts. Run any
command via `dotnet run --project cli/McpDemo.Cli.csproj -- <command>`:

| Command | What it does |
|---|---|
| `init-workspace` | Start local workspace Docker container, wait until ready |
| `run-demo` (alias `deploy`) | Full deploy: **start workspace (if none running)** → connector → build → upload front-end → import definitions → **configure** |
| `upload-front-end` | Build + upload front-end and workspace definitions (no data connector) |
| `upload-endpoints` | Upload only workspace definitions (endpoints + ChatAI tools) |
| `configure` | Apply `workspace-config.json` (search / AI-search / facets / NLP / synonyms) via the workspace's existing admin endpoints |
| `init-project [name]` | Rename the project (updates .sln, .csproj, namespaces) |
| `--help` | List all commands (also `<command> --help`) |

The CLI loads the repo-root `.env` and the same environment variables the scripts used.

### Targeting another demo folder (`--source` + `demo.json`)

Every command accepts a global `--source <dir>` (or the `DEMO_DIR` env var) pointing
at a **demo folder** — so the same CLI can deploy a completely different repo:

```bash
# From this repo, deploy the technical-support demo end-to-end:
dotnet run --project cli/McpDemo.Cli.csproj -- run-demo --source ../technical-support
```

The demo folder describes its own layout in a `demo.json` at its root:

```json
{
  "name": "Technical Support",
  "connectorName": "Technical Support Connector",
  "dataConnector": "data-connector/TechnicalSupport.DataConnector.csproj",
  "frontEnd": "custom-front-end/TechnicalSupport.FrontEnd.csproj",
  "frontEndOutput": "custom-front-end/bin/Release/netstandard2.0/h5",
  "workspaceDefinitions": "workspace-definitions",
  "workspaceConfig": "workspace-config.json"
}
```

When `demo.json` is absent, the CLI falls back to the old convention (single `*.sln`
name + fixed relative paths), so existing demos keep working with no manifest.

### Workspace backend (docker / native)

When a command needs a workspace and none is reachable, `run-demo` starts one. Which
backend it uses is selected by `--backend` (global flag) or the `CURIOSITY_BACKEND`
env var, defaulting to **docker**. Either way, `MSK_JWT_KEY` and the pinned `MSK_*_TOKEN`s
are set on the workspace at launch, so the pinned tokens validate without a UI login.

| Backend | How it starts | Notes |
|---|---|---|
| `docker` (default) | Reuses the `init-workspace` container logic (`docker run` with the tokens as `-e`). | Same behavior as before. |
| `native` | `dotnet run --project <workspace>` in the project's own dir, tokens set as **process env**. | Requires a `workspace` field in `demo.json`. Detaches like `docker -d`; logs go to `workspace-native.log` next to the project. |

```bash
# Start the workspace natively and deploy against it:
dotnet run --project cli/McpDemo.Cli.csproj -- run-demo --source ../technical-support --backend native
```

The native workspace is the `workspace` field in `demo.json` (optional; only needed for
`--backend native`):

```json
{
  "name": "Technical Support",
  "dataConnector": "data-connector/TechnicalSupport.DataConnector.csproj",
  "frontEnd": "custom-front-end/TechnicalSupport.FrontEnd.csproj",
  "frontEndOutput": "custom-front-end/bin/Release/netstandard2.0/h5",
  "workspaceDefinitions": "workspace-definitions",
  "workspace": "../curiosity-workspace/Workspace.csproj"
}
```

### Fully-configured demos (`workspace-config.json`)

`import-workspace-definitions` uploads the endpoints/tools/tasks bundle, but the
admin-UI settings (which fields are searchable, AI-search + chunking, facets,
synonyms, NLP pipeline/spotters/entity-linking, reparse) are **not** in that bundle.
The `configure` step (run automatically at the end of `run-demo`) reads the demo's
optional `workspace-config.json` and applies those settings by calling the
workspace's **existing** admin endpoints (`/api/index/new`, `/api/search/...`,
`/api/nlp/...`, `/api/aisearch/preferences`) — no endpoint is added to the workspace.
Each item is best-effort and non-fatal; failures are reported with a "configure
manually in the admin UI" hint. The `MSK_LIBRARY_TOKEN` must be created by a
**system-admin** user for the admin calls to be authorized. See a full example in
`workspace-config.json` (this repo) and in
`../technical-support/workspace-config.json`.

### Docker Compose

```bash
docker compose up -d workspace                                                                  # start workspace
docker compose run --rm runner dotnet run --project cli/McpDemo.Cli.csproj -- run-demo          # full deploy
docker compose run --rm runner dotnet run --project cli/McpDemo.Cli.csproj -- upload-front-end  # front-end only
docker compose run --rm runner dotnet run --project cli/McpDemo.Cli.csproj -- upload-endpoints  # endpoints only
```

## Architecture

### Data Connector

Per-node schema files in `data-connector/src/nodes/` define the graph data model using `[Node]`, `[Key]`, and `[Property]` attributes:

```csharp
[Node]
public class Medicine {
    [Key] public string Id { get; set; }
    [Property] public string Name { get; set; }
}
```

`Program.cs` connects via `Graph.Connect(url, token, connectorName)`, registers schemas, adds nodes, creates links, and commits. See the `curiosity-data-connector` skill for the full pattern.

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

#### Pinned package set, and the pending h5 → Transpose migration

Both front-end projects (`custom-front-end/`, `recipes/frontend/`) pin the newest
**published** packages: `Mosaik.FrontEnd*` `26.6.1378`, `Tesserae` `2026.6.66910`,
h5 SDK `h5.Target/26.3.64912`. Building needs the h5 compiler on `PATH`:

```bash
dotnet tool install --global h5-compiler   # provides `h5`
export PATH="$PATH:$HOME/.dotnet/tools"
```

The Mosaik repo's own front-end has since moved off h5 to the **Transpose**
compiler (`tps`), but the `Mosaik.FrontEnd*` packages on nuget.org have not been
republished since that move — `26.6.1378` is still an h5 build (its nuspec depends
on `h5` / `h5.core` / `h5.newtonsoft.json`). **So this starter stays on h5**: there
is no Transpose-based `Mosaik.FrontEnd` to consume yet.

When those packages do ship, the migration is mechanical:

| h5 | Transpose |
|---|---|
| `Sdk="h5.Target/…"` | `Sdk="Transpose.Build.Target/…"` |
| `h5` + `h5.core` + `h5.Newtonsoft.Json` | `Transpose.BCL` + `Transpose.Core` + `Transpose.Newtonsoft.Json` |
| `<DefineConstants>H5</DefineConstants>` | `<DefineConstants>TRANSPOSE</DefineConstants>` |
| `h5.json` | `tps.json` |
| `using H5;` | `using Transpose;` |
| `using static H5.Core.dom;` | `using static Transpose.Core.dom;` |
| `dotnet tool install --global h5-compiler` | `dotnet tool install --global Transpose.Compiler` |
| output `bin/Release/netstandard2.0/h5/` | output `bin/Release/netstandard2.0/tps/` |

The output-folder change also affects `demo.json` (`frontEndOutput`) and the CLI's
`upload-front-end` path.

### Workspace Definitions

Scripts in `workspace-definitions/code/` are uploaded to the workspace runtime.
**Run the data connector first** so the `N`/`E` schema constants the scripts
reference exist:

- **`endpoints/`** — REST endpoints with `[endpoint: ...]` headers (e.g. `hello.cs`, `search-medicines.cs`, `medicine-related.cs`, `medicine-similar.cs` (Similarity Engine), `stats.cs`).
- **`scheduled-tasks/`** — cron jobs with `[task: ...]` headers (e.g. `refresh-stats.cs`, which precomputes the snapshot `stats.cs` serves — the cache-stampede-free pattern).
- **`chat-ai-tools/`** — ChatAI tools with `[tools: ...]` headers (e.g. `find-medicines.cs`).

Global scope in endpoints/tasks includes: `Graph`, `Q()`, `Body`, `Headers`, `CurrentUser`, `CurrentEndpointUID`, `CancellationToken`, `Logger`, `ChatAI`, `AgentAI`, `RunEndpointAsync<T>(...)`, `RelayStatusAsync(...)`, `GetSecretAsync(Secrets.X)`. ChatAI tools instead take a `ToolScope scope`. See the `curiosity-endpoints`, `curiosity-scheduled-tasks`, and `curiosity-chat-ai-tools` skills, plus `workspace-definitions/code/INSTRUCTIONS.md`.

Scheduled-task and ChatAI-tool files require a stable, round-tripping `UID128` in their header — mint one with `dotnet run --project Other/FindHardcodedUID -- <prefix>` (in the Curiosity Workspace / Mosaik repo); not every 22-char string is valid.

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
| `CURIOSITY_BACKEND` | No (default: `docker`) | How `run-demo` starts the workspace when none is running: `docker` or `native` (also `--backend`). |
| `MSK_LIBRARY_TOKEN` | Yes | Bearer token for the library surface: data connector + endpoint/tool uploads. Read directly by the CLI and the connector subprocess. |
| `MSK_INTERFACE_TOKEN` | Recommended | Bearer token for front-end upload |
| `MSK_ENDPOINTS_TOKEN` | No | Bearer token for calling custom REST endpoints |
| `MSK_JWT_KEY` | No | Signing key the server derives its token-verification key from (falls back to the graph name when unset). `init-workspace`/Compose pass it to the workspace container. Set it only when **minting** the tokens above (`curiosity-cli generate-jwt-key` / `mint-token`); leave empty when the tokens were created in the admin UI. When set, it must match the key the tokens were minted with, or the server rejects them. |
| `OPENAI_API_KEY` | No | Only if workspace AI provider requires it |

The three `MSK_*_TOKEN`s are the bearer tokens the CLI and data connector use, one per
surface — whether **minted** with the CLI (`init-workspace`/Compose pass them to the
container so it accepts them with no UI login) or **created** in the admin UI. Minted
tokens are genuine signed JWTs the server validates by signature + surface.

## Front-End Cross-Platform Notes

- In C# code, use `Path.Combine` for file paths.
- In `.csproj` `<Exec>` tasks, use forward slashes (`/`) not backslashes.
- Use `ContinueOnError="true"` on upload targets to allow builds to succeed when workspace is unreachable.
