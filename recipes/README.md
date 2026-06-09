# Recipes — standalone learning samples

A curated gallery of small, self-contained samples that show how to build the two
"code-heavy" parts of a Curiosity Workspace. They are **independent reference
projects** — they are *not* part of the Medicine Explorer app or `McpDemo.sln`,
and they use their own example domains. Copy a recipe folder as a starting point,
or read it to learn a pattern, then apply it to your own project.

Each recipe pairs with an AI skill in [`.claude/skills/`](../.claude/skills/) that
explains the pattern in depth — the recipes are the *runnable* counterpart to the
skills.

## Connector recipes — `recipes/connectors/`

One source format per project, each ingesting into the graph via
`Curiosity.Library` (the same SDK the main `data-connector/` uses). Pair with the
[`curiosity-data-connector`](../.claude/skills/curiosity-data-connector/SKILL.md)
skill.

| Recipe | Source format | Teaches |
|---|---|---|
| `CsvSample` | CSV (`CsvHelper`) | Flat rows → typed nodes, composite keys, splitting a delimited column into edges. The best one to read first. |
| `JsonSample` | JSON documents | Nested objects, cross-document references, two-pass ingestion for forward refs. |
| `RestApiSample` | Paginated REST API | Cursor pagination, bearer auth, `Retry-After` / rate-limit handling, local-file fallback. |
| `SqlSample` | SQLite | Relational joins → graph, self-contained seeding (`data/seed.sql`). |

Run one:
```bash
cd recipes/connectors/CsvSample
CURIOSITY_API_TOKEN=<token> dotnet run            # ingest into the workspace
RECIPE_SMOKE=1 dotnet run                          # parse only, don't touch the graph
```
Each has its own `README.md` with the schema, env vars, and sample Shell queries.

> The full connector-recipes collection (S3, Postgres, Mongo, Kafka, PDF, Parquet,
> RSS, Sitemap, GitHub GraphQL, …) lives in the separate `connector-recipes`
> repository — these four are the beginner-friendly core.

## Front-end recipes — `recipes/frontend/FrontEnd.Recipes/`

A single h5/Tesserae/Mosaik project containing ten self-contained UI recipes (each
in `src/Recipes/NN_Name/`). Pair with the
[`curiosity-frontend`](../.claude/skills/curiosity-frontend/SKILL.md) skill.

| # | Recipe | Teaches |
|---|---|---|
| 01 | HelloWorld | A minimal page: routing, `HubStack`, `HubTitle`, basic stacking. |
| 02 | SearchArea | Default search, type-filtered search with facets, and a fully custom result renderer. |
| 03 | Pivot | Tabbed detail layouts (default/justified/centered, cached vs lazy tabs). |
| 04 | SegmentedPivot | Compact segmented toggles for filters / view switches. |
| 05 | NodeRenderer | A custom node schema + `INodeRenderer` (CompactView / PreviewAsync / ViewAsync). |
| 06 | NeighborsGraph | Graph traversal three ways: `Mosaik.API.Query`, `Neighbors`, `GraphExplorerView`. |
| 07 | Dashboard | Stat cards + Plotly charts + async data via `Defer`. |
| 08 | CustomChat | A bespoke chat: custom `PostMessage`, header, examples, per-message actions. |
| 09 | Sidebar | Inject custom sidebar buttons via `App.Sidebar.OnSidebarRebuild_BeforeFooter`. |
| 10 | UserPreferences | A custom preferences page persisting to `LocalStorage`. |

Build & serve it against a running workspace:
```bash
cd recipes/frontend/FrontEnd.Recipes
dotnet build
curiosity-cli serve -s http://localhost:8080 -p bin/Debug/netstandard2.0/h5 -port 5000
#   then allow the dev origin:  MSK_CORS=http://localhost:5000
```

> The full front-end-recipes collection lives in the separate `frontend-recipes`
> repository.

## How these relate to the rest of the starter

```
recipes/connectors/   ── learn  ──►  data-connector/                (your real connector)
recipes/frontend/     ── learn  ──►  custom-front-end/               (your real front-end)
.claude/skills/       ── explain ─►  every part of the workspace
workspace-definitions/code/         endpoints · scheduled-tasks · chat-ai-tools
```
