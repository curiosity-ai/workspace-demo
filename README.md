# Curiosity Workspace Starter

Starter template for building a knowledge-graph application on [Curiosity Workspace](https://curiosity.ai). Includes a data connector, custom front-end, workspace scripts, and a code generator — everything you need to go from data model to working UI.

Works on **macOS**, **Linux**, and **Windows**.

## Architecture

```
generator.json          <- describe your data model here
        |
        v
  generator/            <- generates boilerplate for all three components
        |
        |-- data-connector/       .NET 10 console app - schema + data ingestion
        |-- custom-front-end/     C# -> JS (h5 compiler) - SPA with views + renderers
        +-- workspace-definitions/  endpoints + scheduled tasks + ChatAI tools - uploaded to workspace runtime
```

| Component | What it does |
|---|---|
| **data-connector/** | Defines the graph schema (`[Node]`, `[Key]`, `[Property]`), creates nodes and edges |
| **custom-front-end/** | Search views, node renderers with tabs (overview, relationships, graph), sidebar navigation |
| **workspace-definitions/** | REST endpoints (`code/endpoints/`), scheduled tasks (`code/scheduled-tasks/`), and ChatAI tools (`code/chat-ai-tools/`) that run inside the workspace |
| **.claude/skills/** | AI skills that teach coding agents how to build each part of the workspace |
| **recipes/** | Standalone, runnable connector and front-end learning samples |
| **generator/** | Code generator that reads `generator.json` and produces schema, seed, views, and renderers |
| **workspace-cleaner/** | Utility to delete all domain nodes (useful when re-ingesting from scratch) |

## Prerequisites

| Tool | Install |
|---|---|
| .NET SDK 10.0+ | [dotnet.microsoft.com/download](https://dotnet.microsoft.com/download) |
| Docker | [docker.com](https://www.docker.com/) |
| h5 Compiler | `dotnet tool install --global h5-compiler` |
| Curiosity CLI | `dotnet tool install --global Curiosity.CLI` |

---

## Quick Start (5 steps)

### 0. Copy Environment Variables Template
**macOS / Linux:**
```bash
cp .env.example .env
```

**Windows (PowerShell):**
```powershell
Copy-Item .env.example .env
```
Change `WORKSPACE_INSTANCE` and `WORKSPACE_PORT` if you want to run multiple workspaces simultaneously (see next section).


### 0.1. Run Init Script (Optional)

### 1. Start the workspace

```bash
docker compose up -d workspace
```

First run pulls the image and may take a few minutes. The workspace will be at `http://localhost:8080`.

The instance name and port are read from `.env` (copy from `.env.example` if you haven't already):

| Variable | Default | Purpose |
|---|---|---|
| `WORKSPACE_INSTANCE` | `init` | Unique name — used in container names and local data folder (`./data/<name>/`) |
| `WORKSPACE_PORT` | `8080` | Host port |

To run multiple workspaces simultaneously, create a separate `.env` file per instance with a different name and port, then pass it with `--env-file`:

```bash
docker compose --env-file .env.project2 up -d workspace
```

Or use the CLI (without Compose) — same command on every platform:

```bash
dotnet run --project cli/McpDemo.Cli.csproj -- init-workspace
```

### 2. Configure tokens

You have two options.

**Option A — pinned tokens (no UI login, deploy from scratch).** Set three fixed
secrets in `.env`; `init-workspace` passes them to the workspace container, which
then accepts them as valid bearer tokens, and the CLI uses them for the connector
and uploads. Use long, random values — and don't reuse them in production.

| Variable | Surface |
|---|---|
| `MSK_LIBRARY_TOKEN` | Graph / data connector + endpoint & tool uploads |
| `MSK_INTERFACE_TOKEN` | Front-end upload |
| `MSK_ENDPOINTS_TOKEN` | Calling custom REST endpoints |

**Option B — UI-minted tokens.** Open `http://localhost:8080`, log in
(`admin`/`admin`), finish the setup wizard, then generate tokens in the admin UI
and set them in `.env`:

| Variable | Required | Where to get it                                                                          |
|---|---|------------------------------------------------------------------------------------------|
| `CURIOSITY_API_TOKEN` | **Yes** | Admin UI → Manage → Tokens → New Token → Library → Give it a name  → copy token          |
| `INTERFACE_UPLOAD_TOKEN` | Recommended | Admin UI → Manage → Tokens → New Token → Interface Upload → Give it a name  → copy token |
| `OPENAI_API_KEY` | Only for AI chat | Your OpenAI account                                                                      |

An explicitly-set `CURIOSITY_API_TOKEN` / `INTERFACE_UPLOAD_TOKEN` takes precedence
over the pinned tokens. See [`docs/API-KEYS.md`](docs/API-KEYS.md) for details.

### 3. Run the full deploy

Same command on every platform:

```bash
dotnet run --project cli/McpDemo.Cli.csproj -- run-demo
```

This single command:
1. Pushes schema and seed data to the workspace graph
2. Builds the front-end (C# → JavaScript via h5)
3. Uploads the front-end (if `INTERFACE_UPLOAD_TOKEN` is set)
4. Imports workspace definitions — endpoints, tools, tasks (if `CURIOSITY_API_TOKEN` is set)
5. Applies `workspace-config.json` — full-text search, AI search, facets, synonyms, NLP —
   by calling the workspace's existing admin endpoints (skipped if the file is absent)

### 4. Search configuration is automated

Step 5 above applies the search/AI-search/facet/NLP/synonym settings declared in
[`workspace-config.json`](workspace-config.json), so you normally do **not** need to
click through the admin UI. The `CURIOSITY_API_TOKEN` (or pinned `MSK_LIBRARY_TOKEN`)
must belong to a **system-admin** user for those calls to be authorized. Each item is
best-effort: anything that fails is logged with a "configure manually" hint, and the
manual walkthrough remains in
[`search-configuration/INSTRUCTIONS.md`](search-configuration/INSTRUCTIONS.md) and
[`nlp-configuration/INSTRUCTIONS.md`](nlp-configuration/INSTRUCTIONS.md).

To deploy a **different** demo folder, point the CLI at it with `--source`:

```bash
dotnet run --project cli/McpDemo.Cli.csproj -- run-demo --source ../technical-support
```

The target folder describes its layout in a `demo.json` and its settings in a
`workspace-config.json` (see CLAUDE.md → "Targeting another demo folder").

### 5. Open the app

Navigate to `http://localhost:8080`. You should see:
- **Home**: Search across all data
- **Sidebar**: Quick links to Medicines, Side Effects, and Indications
- **Node renderers**: Click any result to see tabs (Overview, relationships, Graph)

---

## Docker Compose (containerized runner)

If you prefer not to install .NET/h5 locally, use the runner container:

```bash
# Start workspace
docker compose up -d workspace

# Run any CLI command in the container by passing it to the `runner` service.
# Run connector + build + upload (after .env is configured)
docker compose run --rm runner dotnet run --project cli/McpDemo.Cli.csproj -- run-demo

# Or just rebuild and upload the front-end
docker compose run --rm runner dotnet run --project cli/McpDemo.Cli.csproj -- upload-front-end

# Or just upload endpoints and ChatAI tools
docker compose run --rm runner dotnet run --project cli/McpDemo.Cli.csproj -- upload-endpoints
```

---

## CLI Reference

All setup and deploy tasks are subcommands of the cross-platform `McpDemo.Cli`
project — run them the same way on macOS, Linux, and Windows:

```bash
dotnet run --project cli/McpDemo.Cli.csproj -- <command>
```

| Command | What it does |
|---|---|
| `init-workspace` | Starts a local workspace Docker container, waits until ready |
| `run-demo` | Full deploy: data connector → build front-end → upload front-end → import definitions → configure (alias: `deploy`) |
| `upload-front-end` | Build + upload front-end and workspace definitions only (no data connector) |
| `upload-endpoints` | Upload only workspace definitions (endpoints + ChatAI tools) |
| `configure` | Apply `workspace-config.json` (search / AI-search / facets / NLP / synonyms) via the workspace's existing admin endpoints |
| `init-project [name]` | Rename the project (updates .sln, .csproj, namespaces); prompts if no name given |
| `--help` | List all commands (also `<command> --help` for per-command help) |

Every command accepts a global `--source <dir>` (or the `DEMO_DIR` env var) to target a
different demo folder (one containing a `demo.json`). The CLI reads the same `.env` and
environment variables the old scripts did (`CURIOSITY_URL`, `CURIOSITY_API_TOKEN`,
`INTERFACE_UPLOAD_TOKEN`, …).

---

## Running Components Individually

These commands work the same on all platforms:

```bash
# Generate boilerplate from generator.json
dotnet run --project generator/Generator.csproj

# Run the data connector (push schema + data)
dotnet run --project data-connector/McpDemo.DataConnector.csproj

# Build the front-end
dotnet build custom-front-end/McpDemo.FrontEnd.csproj -c Release

# Upload front-end
curiosity-cli upload-front-end -s http://localhost:8080/ -t $INTERFACE_UPLOAD_TOKEN \
  -p custom-front-end/bin/Release/netstandard2.0/h5

# Upload workspace definitions
curiosity-cli import-workspace-definitions -s http://localhost:8080/ -t $CURIOSITY_API_TOKEN \
  --import-path workspace-definitions --zip true

# Wipe all domain nodes (for re-ingestion)
dotnet run --project workspace-cleaner/McpDemo.WorkspaceCleaner.csproj

# Run generator tests
dotnet test generator-tests/Generator.Tests.csproj
```

---

## Generator

The generator reads `generator.json` and produces boilerplate for all three components.

```bash
dotnet run --project generator/Generator.csproj
```

See [`docs/GENERATOR-INPUTS.md`](docs/GENERATOR-INPUTS.md) for the full config reference.

**Key concept**: Per-node files (schemas, seeds, views, renderers) respect the `overwrite` flag. Set `overwrite: true` during scaffolding, then flip to `false` once you customize a file. The generator will skip it on re-run.

---

## AI Skills

This starter ships with **AI skills** in [`.claude/skills/`](.claude/skills/) — focused references that teach AI coding agents (Claude Code and compatible tools) how to build each part of a Curiosity Workspace. Ask an agent to "add an endpoint that returns a medicine's side effects" or "render the Indication node type" and it loads the matching skill automatically.

| Skill | Covers |
|---|---|
| `curiosity-data-connector` | Ingesting data into the graph with `Curiosity.Library` |
| `curiosity-frontend` | The h5/Tesserae/Mosaik front-end (renderers, views, components) |
| `curiosity-endpoints` | REST business logic that runs inside the workspace |
| `curiosity-scheduled-tasks` | Cron jobs + the precompute→snapshot→read pattern |
| `curiosity-chat-ai-tools` | Tools the in-product LLM can call |
| `curiosity-graph-queries` | The `Q()` Query Interface used by all of the above |

See [`.claude/skills/README.md`](.claude/skills/README.md) for the full map.

## Recipes

[`recipes/`](recipes/) holds standalone, runnable learning samples — independent of the Medicine Explorer app, each pairing with a skill above:

- **`recipes/connectors/`** — one-source-format data connectors: `CsvSample`, `JsonSample`, `RestApiSample`, `SqlSample`.
- **`recipes/frontend/`** — a 10-recipe h5/Tesserae gallery (HelloWorld, SearchArea, Pivot, custom node renderer, NeighborsGraph, dashboard, custom chat, sidebar, user preferences).

See [`recipes/README.md`](recipes/README.md) for how to run each.

## Project Structure

```
McpDemo/
├── .env.example                    # Token template
├── generator.json                  # Data model definition
├── docker-compose.yml              # Workspace + runner services
├── Dockerfile                      # Runner image (dotnet + h5 + curiosity-cli)
├── generator/                      # Code generator
├── generator-tests/                # Generator unit tests
├── data-connector/                 # Schema + data ingestion
│   └── src/
│       ├── nodes/                  # Per-node schema classes
│       └── seed/                   # Per-node seed data
├── custom-front-end/               # C# → JS front-end
│   └── src/
│       ├── nodes/                  # Per-node field constants
│       ├── Views/                  # Per-node renderers
│       ├── App.cs                  # Routes + sidebar
│       └── HomeView.cs             # Search home page
├── workspace-definitions/          # Workspace runtime scripts
│   └── code/
│       ├── endpoints/              # REST endpoints
│       ├── scheduled-tasks/        # Cron jobs (precompute snapshots)
│       └── chat-ai-tools/          # ChatAI tools
├── .claude/skills/                 # AI skills for coding agents (6 skills + index)
├── recipes/                        # Standalone connector + front-end learning samples
├── workspace-cleaner/              # Delete all domain nodes
├── cli/                            # Cross-platform C# CLI for setup/deploy
├── docs/                           # Additional documentation
├── workspace-setup/                # Workspace setup guide
├── search-configuration/           # Search setup guide
└── nlp-configuration/              # NLP setup guide
```

## Environment Variables

| Variable | Default | Purpose |
|---|---|---|
| `WORKSPACE_INSTANCE` | `init` | Container name suffix and local data folder name — change per instance when running multiple workspaces |
| `WORKSPACE_PORT` | `8080` | Host port mapped to the workspace container |
| `CURIOSITY_URL` | `http://localhost:8080/` | Workspace URL used by the data connector — must match `WORKSPACE_PORT` |
| `CURIOSITY_API_TOKEN` | — | Required (or set `MSK_LIBRARY_TOKEN`). Data connector + endpoint/tool uploads |
| `INTERFACE_UPLOAD_TOKEN` | — | Recommended (or set `MSK_INTERFACE_TOKEN`). Front-end upload |
| `MSK_LIBRARY_TOKEN` | — | Pinned bearer token for the library surface; used as `CURIOSITY_API_TOKEN` when that's unset |
| `MSK_INTERFACE_TOKEN` | — | Pinned bearer token for front-end upload; used as `INTERFACE_UPLOAD_TOKEN` when that's unset |
| `MSK_ENDPOINTS_TOKEN` | — | Pinned bearer token for calling custom REST endpoints |
| `OPENAI_API_KEY` | — | Only if workspace AI provider requires it |

## Troubleshooting

| Problem | Solution |
|---|---|
| Workspace not reachable | Run `docker compose up -d workspace` and wait for healthy status (`docker ps`) |
| Front-end not uploaded | Set `INTERFACE_UPLOAD_TOKEN` in `.env` and re-run `... -- upload-front-end` |
| Endpoints not uploaded | Set `CURIOSITY_API_TOKEN` in `.env` and re-run `... -- upload-endpoints` |
| Search returns no results | Enable Full-Text Search on node types in the workspace admin UI |
| `import-workspace-definitions` not found or `--zip` unrecognized | Upgrade Curiosity CLI: `dotnet tool update --global Curiosity.CLI` |

## Windows Setup Notes

- **Docker Desktop**: Install Docker Desktop for Windows with WSL 2 backend enabled.
- **CLI**: The setup/deploy commands run through `dotnet run --project cli/McpDemo.Cli.csproj -- <command>` — identical to macOS and Linux, no PowerShell execution-policy changes required.
- **.env file**: Copy `.env.example` to `.env` using `Copy-Item .env.example .env`.
- **Workspace installer**: On Windows, you can also install the workspace natively using the installer from the Curiosity website instead of Docker.
