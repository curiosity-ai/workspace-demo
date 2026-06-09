# Curiosity Workspace — AI Skills

This folder holds **skills** for AI coding agents (Claude Code and compatible
tools). A skill is a focused reference, in `<skill-name>/SKILL.md`, that an agent
loads on demand when a task matches the skill's `description`. Together they teach
an agent how to build every part of a Curiosity Workspace application — so "add a
search endpoint", "render this node type", or "ingest this CSV" produces correct,
idiomatic code without re-deriving the platform's conventions each time.

These are checked into the repo on purpose: they travel with the starter, so
anyone (or any agent) who clones it inherits the same knowledge.

## The skills

| Skill | Covers | When it fires |
|---|---|---|
| [`curiosity-data-connector`](curiosity-data-connector/SKILL.md) | Ingest a source (CSV/JSON/REST/SQL/…) into the graph with `Curiosity.Library`: schema attributes, `TryAdd`/`Link`, deterministic keys, commit/verify. | Editing `data-connector/` or anything using `Graph.Connect` / `[Node]`. |
| [`curiosity-frontend`](curiosity-frontend/SKILL.md) | The H5/Tesserae/Mosaik SPA: `INodeRenderer`, search views, routing + sidebar, components (SearchArea, Neighbors, charts), custom chat, build/upload. | Editing `custom-front-end/` or anything `IComponent` / `Router.Register`. |
| [`curiosity-endpoints`](curiosity-endpoints/SKILL.md) | REST business logic that runs in the workspace: header attributes, the global scope, pagination/search/LLM patterns, calling endpoints. | Files with `[endpoint: Curiosity.Endpoints.*]`. |
| [`curiosity-scheduled-tasks`](curiosity-scheduled-tasks/SKILL.md) | Cron jobs in the workspace: `[task: …]` headers, the precompute→snapshot→read pattern, safe unattended execution. | Files with `[task: Curiosity.Tasks.*]`. |
| [`curiosity-chat-ai-tools`](curiosity-chat-ai-tools/SKILL.md) | Tools the in-product LLM can call: `[tools: …]` headers, the `ToolScope`, `[Tool]`/`[Parameter]`, grounding with snippets, enabling tools in a chat. | Files with `[tools: Curiosity.ChatAITools.*]`. |
| [`curiosity-graph-queries`](curiosity-graph-queries/SKILL.md) | The Query Interface (`Q()` / `Mosaik.API.Query` / `graph.QueryAsync`): traversal, filtering, emit, full-text + similarity search, bulk edge writes, the admin Shell. | Any graph query, in any of the four contexts. |

The skills cross-reference each other — graph queries underpin the other five, so
start there if you're new to the platform.

## How the pieces fit together

```
                    generator.json  ──►  generator/  ──►  scaffolds the three components
                                                            │
data-connector/  ─────────────►  ┌──────────────────────────────────────┐
  (Curiosity.Library)            │     Curiosity Workspace (graph DB)     │
                                 │                                        │
workspace-definitions/code/      │   nodes • edges • search • NLP • AI    │
  endpoints/        ───────────► │                                        │ ◄─── custom-front-end/
  scheduled-tasks/  ───────────► │                                        │      (H5 / Tesserae / Mosaik)
  chat-ai-tools/    ───────────► └──────────────────────────────────────┘
```

- **Data connector** writes the graph from the outside (`Curiosity.Library`).
- **Workspace definitions** (endpoints, scheduled tasks, chat-AI tools) run
  *inside* the workspace with direct graph + LLM access.
- **Front-end** reads the graph and calls endpoints to render the UI.
- **The Query Interface** is the common thread used by all of them.

## Using these with Claude Code

Claude Code discovers skills under `.claude/skills/` automatically and loads the
relevant `SKILL.md` when your request matches its `description`. You don't have to
name a skill — just ask for the task ("add an endpoint that returns side effects
for a medicine") and the matching skill is pulled in. To browse them yourself,
open any `SKILL.md`.

For broader project orientation see the repo's `README.md`, `AGENTS.md`, and
`CLAUDE.md`; for the per-component how-tos see the `INSTRUCTIONS.md` files under
`workspace-definitions/`, `search-configuration/`, and `nlp-configuration/`.
