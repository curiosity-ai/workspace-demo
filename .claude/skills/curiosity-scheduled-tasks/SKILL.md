---
name: curiosity-scheduled-tasks
description: Use when writing or editing a Curiosity Workspace scheduled task — a C# script under `workspace-definitions/code/scheduled-tasks/*.cs` that runs on a cron schedule inside the workspace runtime, with the same graph/LLM scope as an endpoint. The canonical use is precomputing heavy aggregates into a snapshot node so endpoints can serve them instantly (cache-stampede-free). TRIGGER when a `.cs` file starts with `[task: Curiosity.Tasks.Name(...)]` / `[task: Curiosity.Tasks.Schedule("…")]` / `[task: Curiosity.Tasks.UID(...)]`; when someone asks to "run something on a cron", "schedule a job", "precompute a dashboard", "nightly/periodic refresh", "background maintenance task", or "recompute X every N minutes". SKIP for OS cron/systemd timers, CI schedules, and front-end timers.
---

# Building Curiosity Workspace Scheduled Tasks

A **scheduled task** is a C# script the workspace runs on a **cron schedule**
(not in response to a request). It has the same in-process scope as an endpoint —
`Graph`, `Q()`, `ChatAI`, `Logger` — so it can read and write the graph. The
value you `return` is stored on the task's run record (handy for surfacing the
last result in the admin UI).

In this starter, task files live under
`workspace-definitions/code/scheduled-tasks/` and upload with the rest of the
workspace definitions (`run-demo` / `upload-endpoints`). You can also create/edit
them live in **Management → Scheduled Tasks**.

> There are two task folders the platform recognises: `code/scheduled-tasks/`
> (general scheduled tasks — use this by default) and
> `code/data-connector-tasks/` (tasks tied to a data-connector workflow). Same
> script model and headers; pick the folder that matches intent.

## 1. Anatomy of a task file

A `[task: ...]` header, then top-level statements (helper `class`es allowed).

```csharp
[task: Curiosity.Tasks.Name("Refresh Stats")]
[task: Curiosity.Tasks.UID("StatsRefresh1111111111")]
[task: Curiosity.Tasks.Schedule("*/15 * * * *")]

Logger.LogInformation("Task ran at {At:u}", DateTimeOffset.UtcNow);
return new { ok = true, at = DateTimeOffset.UtcNow.ToString("o") };
```

### Header attributes

| Attribute | Purpose |
|---|---|
| `Curiosity.Tasks.Name("…")` | **Required.** Human-readable task name (shown in the admin UI). |
| `Curiosity.Tasks.UID("…")` | **Required.** Stable 22-char base58 `UID128`. Keeps the task identity stable across re-uploads (so edits/history aren't orphaned). **Not every 22-char string is valid** — `UID128.Parse(s).ToString()` must equal `s`. Reuse the same UID forever for a given task. |
| `Curiosity.Tasks.Schedule("cron")` | **Required.** 5-field cron (`min hour day-of-month month day-of-week`). |
| `Curiosity.Tasks.Disabled` | Optional — registers the task but doesn't run it. |

Cron quick reference: `*/15 * * * *` every 15 min · `0 * * * *` hourly ·
`0 1 * * *` daily at 01:00 UTC · `0 2 * * 1` Mondays at 02:00 UTC. Times are UTC.

## 2. Scope

Same back-end scope as endpoints: `Graph`, `Q()` / `Query()`, `ChatAI`,
`AgentAI`, `Logger`, `CancellationToken`. Read the graph with `Q()` (see
`curiosity-graph-queries`); write with `Graph.GetOrAddLockedAsync(...)` +
`Graph.CommitAsync(...)`. Because a task runs unattended, **never throw out of the
top level** — catch, log, and return a failure object so the run record stays
clean and any previous good state is preserved.

## 3. The headline pattern: precompute → snapshot → read

The reason scheduled tasks matter for a workspace: move expensive aggregation
**off the request path**. A dashboard that scans thousands of nodes shouldn't
recompute on every page load, and concurrent loads shouldn't stampede. So:

1. A **scheduled task** owns the heavy compute, runs on a cron, and writes the
   whole result as JSON into one reserved-key snapshot node (last-write-wins,
   idempotent).
2. A **read-only endpoint** only ever *reads* that snapshot. Constant, tiny
   latency; no recompute on the request path, ever.

Keep the response shape and `SnapshotKey` **byte-for-byte identical** in both
files — they compile independently, so any drift silently breaks
deserialization.

**The task** (`workspace-definitions/code/scheduled-tasks/refresh-stats.cs`):
```csharp
[task: Curiosity.Tasks.Name("Refresh Stats")]
[task: Curiosity.Tasks.UID("StatsRefresh1111111111")]
[task: Curiosity.Tasks.Schedule("*/15 * * * *")]

class StatsResponse
{
    public int MedicineCount    { get; set; }
    public int SideEffectCount  { get; set; }
    public int IndicationCount  { get; set; }
    public string GeneratedAtUtc { get; set; }
    public bool FromCache        { get; set; }
}

const string SnapshotKey = "__stats_snapshot_v1";

try
{
    var stats = new StatsResponse
    {
        MedicineCount   = (int)Q().StartAt(N.Medicine.Type).Count(),
        SideEffectCount = (int)Q().StartAt(N.SideEffect.Type).Count(),
        IndicationCount = (int)Q().StartAt(N.Indication.Type).Count(),
        GeneratedAtUtc  = DateTime.UtcNow.ToString("o"),
        FromCache       = false,
    };

    var json   = Newtonsoft.Json.JsonConvert.SerializeObject(stats);
    var locked = await Graph.GetOrAddLockedAsync(N.StatsSnapshot.Type, SnapshotKey);
    locked.SetString(N.StatsSnapshot.Id, SnapshotKey);
    locked.SetString(N.StatsSnapshot.Content, json);
    locked.SetString(N.StatsSnapshot.CreatedAt, stats.GeneratedAtUtc);
    await Graph.CommitAsync(locked);

    Logger.LogInformation("Stats snapshot refreshed: {M} medicines", stats.MedicineCount);
    return new { ok = true, generatedAtUtc = stats.GeneratedAtUtc };
}
catch (Exception ex)
{
    // Don't throw — log and report failure; the previous good snapshot stays in place.
    Logger.LogError(ex, "Stats snapshot refresh failed");
    return new { ok = false, error = ex.Message };
}
```

**The companion endpoint** (`workspace-definitions/code/endpoints/stats.cs`) only
reads the snapshot — see the body in `curiosity-endpoints`; the key moves are:
```csharp
const string SnapshotKey = "__stats_snapshot_v1";
var cached = Q().StartAt(N.StatsSnapshot.Type, SnapshotKey).AsEnumerable().FirstOrDefault();
if (cached != null && cached.UID.IsNotNull())
{
    var hit = Newtonsoft.Json.JsonConvert.DeserializeObject<StatsResponse>(cached.GetString(N.StatsSnapshot.Content));
    if (hit != null) { hit.FromCache = true; return hit; }
}
return new StatsResponse { FromCache = false, GeneratedAtUtc = null }; // cold cache → UI shows "preparing…"
```

The snapshot node type (`StatsSnapshot` with `Id` key + `Content`/`CreatedAt`
properties) is just another node — add it to your schema in the data connector,
or `GetOrAddLockedAsync` will create instances against a registered type.

## 4. Other good uses

- **Edge inference:** periodically link nodes that share a property (the `.Tx()`
  bulk-edge pattern from `curiosity-graph-queries`).
- **Data hygiene:** delete stale/orphaned nodes, normalise fields.
- **Sync:** pull from an external system on a cadence (often paired with the data
  connector).

## 5. Pitfalls

- **Throwing out of the task.** Always `try/catch` at top level — an unhandled
  throw makes the run record an error and can leave half-written state. Log and
  return a failure object instead.
- **Snapshot/endpoint drift.** The response class + `SnapshotKey` must match the
  reader exactly, or deserialization silently fails.
- **Cron interval shorter than the compute time.** Two overlapping runs race on
  the snapshot. Set the interval comfortably above the actual compute time.
- **Non-round-tripping UID.** Mint a real `UID128`; don't hand-type 22 random
  characters. A stale/duplicate UID detaches edit history.
- **Local time assumptions.** Cron is UTC.

## 6. Reference

- **Query chain (`Q()`), `.Count()`, snapshot reads:** `curiosity-graph-queries`.
- **The read-only companion endpoint:** `curiosity-endpoints`.
- **Live example in this repo:** `workspace-definitions/code/scheduled-tasks/`
  plus its companion endpoint in `workspace-definitions/code/endpoints/`.
