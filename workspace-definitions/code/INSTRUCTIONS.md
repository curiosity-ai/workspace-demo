# Workspace Definitions (Endpoints, Scheduled Tasks, ChatAI Tools)

Scripts in this directory run **inside** the Curiosity Workspace runtime. They use
a special C# scripting syntax (header attributes + a script body) and are uploaded
with `curiosity-cli`. Each script has direct, in-process access to the graph
(`Graph`, `Q()`), the LLM (`ChatAI`), and the request context.

> **For the full reference, see the AI skills in [`.claude/skills/`](../../.claude/skills/):**
> [`curiosity-endpoints`](../../.claude/skills/curiosity-endpoints/SKILL.md),
> [`curiosity-scheduled-tasks`](../../.claude/skills/curiosity-scheduled-tasks/SKILL.md),
> [`curiosity-chat-ai-tools`](../../.claude/skills/curiosity-chat-ai-tools/SKILL.md),
> [`curiosity-graph-queries`](../../.claude/skills/curiosity-graph-queries/SKILL.md).
> This file is the quick orientation; the skills are the deep reference.

## Upload

```bash
# Upload everything in this folder (endpoints + scheduled tasks + ChatAI tools)
curiosity-cli import-workspace-definitions -s http://localhost:8080/ -t $CURIOSITY_API_TOKEN \
  --import-path workspace-definitions --zip true
```

Or use the CLI: `dotnet run --project cli/McpDemo.Cli.csproj -- run-demo` (full
deploy) or `... -- upload-endpoints` (definitions only). You can also create/edit
each of these live in **Management** in the workspace admin UI.

> **Order matters:** the scripts reference `N.*` / `E.*` constants generated from
> the registered schema, so **run the data connector first** (it registers the
> schema) before uploading definitions. `run-demo` does this for you.

## Structure

```
workspace-definitions/code/
├── endpoints/                 # REST endpoints  → Management → Endpoints
│   ├── hello.cs               #   minimal example
│   ├── search-medicines.cs    #   paginated full-text search
│   ├── medicine-related.cs    #   graph traversal (side effects / indications / substitutes)
│   ├── medicine-similar.cs    #   Similarity Engine — "more like this" (fused signals)
│   └── stats.cs               #   READ-ONLY: serves the precomputed snapshot
├── scheduled-tasks/           # Cron jobs    → Management → Scheduled Tasks
│   └── refresh-stats.cs       #   precomputes the snapshot stats.cs reads
└── chat-ai-tools/             # LLM tools    → Management → ChatAI Tools
    └── find-medicines.cs      #   lets the chat look medicines up in the graph
```

The `refresh-stats` task + `stats` endpoint are a worked example of the
**precompute → snapshot → read** pattern: the task owns the heavy aggregation on a
cron and writes a `StatsSnapshot` node; the endpoint only ever reads it.

## Endpoints

Plain `.cs` files: a header of `[endpoint: ...]` attributes, then a script body.
**The value you `return` is the HTTP response.**

```csharp
[endpoint: Curiosity.Endpoints.Path("hello")]
[endpoint: Curiosity.Endpoints.AccessMode("AllUsers")]   // Unrestricted | AllUsers | AdminOnly

// In scope: Graph, Q(), Body, CurrentUser, Header, ChatAI, Logger, CancellationToken, …
return "Hello World";
```

Other header attributes: `CacheFor(seconds)`, `ReadOnly`, `SyncWithRequest`
(omit for long-running *pooling* mode), `EnableMonitoring`, `AccessGroup("uid")`.
Full scope + patterns (pagination, search, similarity, LLM, custom chat) are in
the `curiosity-endpoints` skill.

## Scheduled Tasks

```csharp
[task: Curiosity.Tasks.Name("Refresh Stats")]
[task: Curiosity.Tasks.UID("StatsReFresh1111111111")]   // stable, round-tripping UID128
[task: Curiosity.Tasks.Schedule("*/15 * * * *")]        // 5-field cron, UTC

Logger.LogInformation("ran at {0:u}", DateTimeOffset.UtcNow);
```

Same scope as endpoints; runs on the cron instead of on request. Don't throw out
of the top level — catch, log, and return a status object. See the
`curiosity-scheduled-tasks` skill.

## ChatAI Tools

A class with `[Tool]` methods (first parameter `ToolScope scope`); end the file
with `return new <ClassName>();`.

```csharp
[tools: Curiosity.ChatAITools.UID("FindMeDicines111111111")]
[tools: Curiosity.ChatAITools.DisplayName("Find medicines")]
[tools: Curiosity.ChatAITools.Description("Detailed description — the model reads this to decide when to call the tool.")]
[tools: Curiosity.ChatAITools.AccessMode("AllUsers")]

public class FindMedicinesTool
{
    [Tool("What this method does")]
    public static async Task<string> Find(ToolScope scope,
        [Parameter("Description of the argument", required: true)] string query)
    {
        scope.SetToolCallDisplayName($"Searching for '{query}'");
        var results = scope.Q().StartAt(N.Medicine.Type).Take(10).AsEnumerable().ToList();
        return results.ToJson();
    }
}

return new FindMedicinesTool();
```

### Connecting a tool to a chat

Tools fire only when **enabled** for the chat. Pass the tool's UID — it must match
`Curiosity.ChatAITools.UID`:

```csharp
// front-end
Mosaik.API.ChatAI.PostMessage(chatUID, message,
    useTools: new UID128[] { (UID128)"FindMeDicines111111111" },
    cancellationToken: ct);
```

> Mint stable, round-tripping `UID128` values with
> `dotnet run --project Other/FindHardcodedUID -- <prefix>` (in the Curiosity
> Workspace / Mosaik repo). Not every 22-char string is a valid UID — see the
> `curiosity-scheduled-tasks` / `curiosity-chat-ai-tools` skills.
