---
name: curiosity-graph-queries
description: Use when reading from or traversing a Curiosity Workspace knowledge graph with the Query Interface — the `Q()` / `Mosaik.API.Query` / `graph.QueryAsync(...)` fluent query builder. Covers the four places you write queries (the admin Shell, back-end code surfaces like endpoints/scheduled-tasks/chat-ai-tools, the data connector, and the front-end), the chain methods (StartAt, Out/In, Where, Take/Skip, Emit/EmitCount/EmitSummary, similarity + full-text search, Tx edge writes), and how to materialize results. TRIGGER when code calls `Q()`, `Q().StartAt(...)`, `Query()`, `Mosaik.API.Query.StartAt(...)`, `graph.QueryAsync(q => ...)`, `.Emit(...)`, `.EmitNeighborsSummary()`, `.StartAtSimilarText(...)`, `.StartSearch(...)`, `.Tx().AddUniqueEdgeTo(...)`; when someone asks how to "query the graph", "traverse edges", "find neighbors", "run a query in the Shell", or "interact with the graph database". SKIP for SQL/Cypher/Gremlin against other databases and for plain in-memory LINQ unrelated to the graph.
---

# Querying the Curiosity Graph (the Query Interface)

Everything you read out of a Curiosity Workspace goes through one fluent query
builder. The same chain (`StartAt → traverse → filter → emit`) shows up in four
places, with small differences in how you **start** the query and how you
**materialize** the result:

| Where | How you start a query | How you read results |
|---|---|---|
| **Admin Shell** (Management → Shell) | `Q()` / `Query()` is in scope | `return Q()...Emit("N");` — the Shell renders it |
| **Back-end code** (endpoints, scheduled tasks, chat-AI tools) | `Q()` / `Query()` is in scope | `.Emit(...)` (return it) or `.AsEnumerable()` / `.Count()` |
| **Data connector** (`Curiosity.Library`) | `graph.QueryAsync(q => q.StartAt(...))` | `resp.GetEmitted("N")` / `resp.GetEmittedCount("C")` |
| **Front-end** (H5/Tesserae) | `Mosaik.API.Query.StartAt(...)` | `await ...GetAsync()` / `GetUIDsAsync()` (subset of methods) |

The graph is **typed**: nodes have a *type* (e.g. `Medicine`), a unique *key*,
indexed *properties*, and *edges* to other nodes. Edges are **named and
directional** and come in forward/reverse pairs (e.g. `HasSideEffect` /
`SideEffectOf`). A query anchors at some node(s), walks edges, filters, and emits
a result set. Field/edge names come from the generated `N` / `E` constants — use
them (`N.Medicine.Name`, `E.HasSideEffect`) instead of string literals so a
schema rename is a compile error, not a silent empty result.

## 1. The Shell — your REPL for the graph

The fastest way to explore a graph and validate ingestion. **Management → Shell**
(admin only): paste a snippet, hit run. The back-end scope (`Q()`, `Graph`,
`Logger`, …) is in scope and whatever you `return` is rendered.

```csharp
// First 10 medicines
return Q().StartAt(N.Medicine.Type).Take(10).Emit("N");

// Follow a relationship: side effects of one medicine (by key)
return Q().StartAt(N.Medicine.Type, "augmentin-625-duo").Out(N.SideEffect.Type, E.HasSideEffect).Emit("N");

// Newest-first over timestamped nodes
return Q().StartAt(N.SupportCase.Type).SortByTimestamp(oldestFirst: false).Take(10).Emit("N");

// Best one-line smoke test that ingestion + edges worked:
return Q().StartAt(N.Medicine.Type).EmitNeighborsSummary();

// Whole-graph relationship summary (every type and how it links)
return Q().EmitNeighborsSummary();

// Filter on a property
return Q().StartAt(N.Medicine.Type)
          .Where(n => n.GetString(N.Medicine.Name).Contains("paracetamol"))
          .Emit("N");
```

Use the Shell to draft a query, *then* paste the working chain into an endpoint
or task. Always put 3–5 sample Shell queries in a README so others can verify the
graph.

## 2. Anchoring: `StartAt(...)`

Every query begins by anchoring at one or more nodes.

```csharp
Q().StartAt(N.Medicine.Type)                       // all nodes of a type
Q().StartAt(N.Medicine.Type, "augmentin-625-duo")  // one node by (type, key)
Q().StartAt(N.Medicine.Type, "key1", "key2")       // several keys of one type
Q().StartAt(uid)                                    // a specific UID128
Q().StartAt(uid1, uid2)                             // several UIDs
```

`Node.GetUID(type, key)` resolves a `(type, key)` to a `UID128` without a query —
handy inside `.IsRelatedTo(...)` / `.Where(...)`.

## 3. Traversing edges: `Out(...)` / `In(...)`

Walk along a named edge. Pass the **target node type** and the **edge name** so
the planner can use the index. `Out` follows the forward edge, `In` the reverse.

```csharp
// Medicine → its side effects
Q().StartAt(N.Medicine.Type, key).Out(N.SideEffect.Type, E.HasSideEffect)

// SideEffect → medicines that have it (reverse direction)
Q().StartAt(N.SideEffect.Type, "nausea").In(N.Medicine.Type, E.HasSideEffect)

// Multi-hop: medicine → its substitutes → their indications
Q().StartAt(N.Medicine.Type, key)
   .Out(N.Medicine.Type, E.HasSubstitute)
   .Out(N.Indication.Type, E.HasIndication)

// Conditional traversal on edge metadata
Q().StartAt(N.Medicine.Type).OutWhere(N.SideEffect.Type, E.HasSideEffect, edge => /* predicate */ true)
```

`Out()` / `In()` with no arguments walk **all** edges — useful for "give me every
neighbour" (e.g. feeding `GraphExplorerView`), but prefer typed traversal in hot
paths.

## 4. Filtering

```csharp
.Where(n => n.GetString(N.Medicine.Name).Contains("acid"))   // property predicate
.WhereString(N.Medicine.TherapeuticClass, "Antibiotic")       // exact string match
.OfType(N.Medicine.Type)                                      // keep only one type
.IsRelatedTo(Node.GetUID(N.Indication.Type, "fever"))         // connected to a node
.IsNotRelatedTo(...)                                          // not connected
.Distinct()                                                   // de-dupe
```

Read fields off a node with the typed getters: `n.GetString(field)`,
`n.GetInt(field)`, `n.GetTime(field)`, `n.GetDouble(field)`. Always read by `N.*`
constant.

## 5. Pagination & ordering

```csharp
.Skip(page * pageSize).Take(pageSize)        // page through results
.SortByTimestamp(oldestFirst: false)         // order timestamped nodes (newest first)
```

## 6. Emitting & materializing (back-end / Shell)

`.Emit(...)` packages results under a label for the **caller** (the Shell, or a
front-end calling an endpoint). The other terminals pull results **into your
code**.

```csharp
// Package for the response (endpoints/Shell usually return this directly)
return Q().StartAt(N.Medicine.Type).Take(50).Emit();          // anonymous label
return Q().StartAt(N.Medicine.Type).Take(50).Emit("Medicines", new[] { N.Medicine.Name });  // project fields

// Cheap aggregates
long total = Q().StartAt(N.Medicine.Type).Count();
bool any   = Q().StartAt(N.Medicine.Type).Any();

// Pull nodes into C# for arbitrary logic
foreach (var n in Q().StartAt(N.Medicine.Type).AsEnumerable())
    Logger.LogInformation(n.GetString(N.Medicine.Name));

var first = Q().StartAt(N.Medicine.Type, key).AsEnumerable().FirstOrDefault();

// High-level stats — the smoke checks
Q().StartAt(N.Medicine.Type).EmitSummary();           // counts/fields for one type
Q().StartAt(N.Medicine.Type).EmitNeighborsSummary();  // + how it relates to neighbours
```

Terminals: `AsEnumerable()`, `AsUIDEnumerable()`, `AsEnumerableWithEdges()`,
`AsScoredUIDEnumerable()`, `Count()`, `Any()`, `First()/FirstOrDefault()`,
`Single()/SingleOrDefault()`. Set operations: `Concat`, `Intersect`, `Except`.

## 7. Full-text & similarity search

Full-text search (requires FTS enabled on the type/field in the admin UI — see
`search-configuration/`):

```csharp
return Q().StartSearch(N.Medicine.Type, N.Medicine.Name,
                       SearchExpression.For(SearchToken.StartsWith(query), query))
          .Skip(page * pageSize).Take(pageSize).Emit();
```

Vector / semantic similarity (requires AI Search enabled). `EmitWithScores()`
returns nodes with relevance scores; the front-end can sort a `SearchArea` by
them:

```csharp
return Q().StartAtSimilarText(query, nodeTypes: new[] { N.Medicine.Type }, count: 50).EmitWithScores();

// Similarity filtered by a graph relationship
return Q().StartAtSimilarText(query, nodeTypes: new[] { N.Medicine.Type }, count: 500)
          .IsRelatedTo(Node.GetUID(N.Indication.Type, indication))
          .EmitWithScores();
```

### The Similarity Engine — multi-signal "more like this"

`StartAtSimilarText` is a single embedding lookup. The **Similarity Engine**
([docs](https://docs.curiosity.ai/workspace-build/similarity-and-vector-search/similarity-engine))
goes further: it fuses *several* heterogeneous signals — text embeddings **plus**
graph traversals (shared neighbours, declared relationships) — into one ranked
list. Use it for "find items like *this node*" (item-to-item), as opposed to
"find items matching this *text*".

```csharp
var result = await Q()
    .StartAt(seedUID)                                   // ctx.Subjects = the seed(s)
    .ToSimilarity(o => o.MaxCandidates(200).MaxCandidatesPerSignal(100))

    // A vector signal (needs AI Search on the field; empty if not enabled):
    .AddSignal("SimilarName", s => s.Weight(1.0f).Limit(100).From(ctx => ctx.Graph.Query()
        .StartAtSimilarText(seedName, nodeTypes: new[] { N.Medicine.Type }, count: 100)
        .Except(ctx.Subjects).AsUIDEnumerable()))

    // A graph signal — medicines that share a side effect with the seed:
    .AddSignal("SharedSideEffects", s => s.Weight(0.7f).From(ctx => ctx.Graph.Query()
        .StartAt(ctx.Subjects).Out(N.SideEffect.Type, E.HasSideEffect).Out(N.Medicine.Type, E.HasSideEffect)
        .Except(ctx.Graph.Query().StartAt(ctx.Subjects)).AsUIDEnumerable()))

    .Fuse(f => f.UsingReciprocalRankFusion(o => o.RankOffset(60)))   // or .UsingMaxScore() / .UsingMergedScores((a,b)=>…)

    .AddRule("ClassFilter", r =>                                     // optional post-fusion rules
    {
        r.Enabled(!string.IsNullOrEmpty(klass));
        r.Filter((ctx, cands) => ctx.Graph.Query().StartAt(cands)
            .Where(n => n.GetString(N.Medicine.TherapeuticClass) == klass).AsUIDEnumerable());
    })
    .ExecuteAsync(CancellationToken);

// result is a SimilarityResult:
//   result.Scores  : Dictionary<UID128, float>  — the final fused ranking
//   result.Signals : per-signal breakdown (when EnableExplanations(true) is set)
return result.Scores.OrderByDescending(kv => kv.Value).Take(25).ToList();
```

API pieces:
- `.ToSimilarity(o => o.MaxCandidates(n).MaxCandidatesPerSignal(n).EnableExplanations(b).TrackProgress(p => …))`
- `.AddSignal(name, s => s.Describe(…).Weight(f).Limit(n).From(ctx => IEnumerable<UID128>) | .FromAsync(async ctx => …))`
  — `ctx.Subjects` is the seed `UID128[]`; `ctx.Graph.Query()` builds the signal's query.
- `.Fuse(f => f.UsingReciprocalRankFusion(o => o.RankOffset(k)) | .UsingMaxScore() | .UsingMergedScores((a,b) => …))`
- `.AddRule(name, r => r.Filter((ctx, cands) => keepUIDs) | .BoostByRank(ctx => rankedUIDs, weight, topK, contributesAs) | .TransformFusedScore((ctx, uid, score) => newScore))`, gated with `r.Enabled(bool)`.
- `.ExecuteAsync(ct)` → `SimilarityResult { Dictionary<UID128,float> Scores; Dictionary<string,Dictionary<UID128,float>> Signals; … }`.

Graceful degradation: a vector signal whose index isn't enabled just returns
nothing, and the graph signals still rank results. Live example:
`workspace-definitions/code/endpoints/medicine-similar.cs`.

## 8. Writing edges in bulk: `.Tx()`

Read-then-link in one transaction. Useful for inferring edges after ingestion
(e.g. linking medicines that share an indication). Run in the Shell or a
scheduled task:

```csharp
foreach (var indicationNode in Q().StartAt(N.Indication.Type).AsEnumerable())
{
    var name = indicationNode.GetString(N.Indication.Name);
    await Q().StartAt(N.Medicine.Type)
             .Where(n => n.GetString(N.Medicine.Name).Contains(name))
             .Tx()
             .AddUniqueEdgeTo(E.HasIndication, indicationNode.UID)
             .AddUniqueEdgeFrom(E.IndicationOf, indicationNode.UID)
             .CommitAsync();
}
```

## 9. From the data connector (`graph.QueryAsync`)

`Q()` is **not** a top-level global in a connector — go through the connected
`graph`. Use this to verify counts after ingestion:

```csharp
var resp  = await graph.QueryAsync(q => q.StartAt(nameof(Nodes.Medicine)).EmitCount("C"));
var count = resp.GetEmittedCount("C");

var resp2 = await graph.QueryAsync(q => q.StartAt(nameof(Nodes.Medicine)).Take(10).Emit("N", new[] { nameof(Nodes.Medicine.Name) }));
foreach (var n in resp2.GetEmitted("N")) Console.WriteLine(n.GetField<string>(nameof(Nodes.Medicine.Name)));
```

## 10. From the front-end (`Mosaik.API.Query`)

The front-end exposes a **subset** focused on neighbour traversal. Start from a
UID or `(type, key)`, traverse, then `GetAsync()` (full nodes) or `GetUIDsAsync()`
(UIDs only). **Default cap is 50** — add `.Take(n)` or `.TakeAll()` for more (use
`TakeAll` with care).

```csharp
var nodes = await Mosaik.API.Query.StartAt(N.Medicine.Type, "augmentin-625-duo")
                       .Out(N.SideEffect.Type, E.HasSideEffect).GetAsync();

var uids  = await Mosaik.API.Query.StartAt(node.UID).Out(N.Indication.Type, E.HasIndication).TakeAll().GetUIDsAsync();

// Merge two traversals; paginate
var merged = q5.Union(q6).Skip(10).Take(10);
```

Front-end queries can be **passed un-materialized** to components (`Neighbors`,
`SearchRequest.WithTargetQuery(...)`) — see the `curiosity-frontend` skill.

## 11. Common chain segments (quick reference)

| Method | Purpose |
|---|---|
| `StartAt(type)` / `StartAt(type, key)` / `StartAt(uid)` | Anchor the traversal |
| `Out(type, edge)` / `In(type, edge)` | Walk forward / reverse along an edge |
| `Where(n => …)` / `WhereString(field, value)` | Filter on properties |
| `IsRelatedTo(uid)` / `IsNotRelatedTo(uid)` | Connectivity filter |
| `OfType(type)` / `Distinct()` | Type filter / de-dupe |
| `Take(n)` / `Skip(n)` / `SortByTimestamp(oldestFirst)` | Page & order |
| `Emit(...)` / `EmitCount(...)` / `EmitWithScores()` | Package results for the caller |
| `EmitSummary()` / `EmitNeighborsSummary()` | High-level stats (smoke checks) |
| `AsEnumerable()` / `AsUIDEnumerable()` / `Count()` / `Any()` | Materialize in code |
| `StartSearch(type, field, SearchExpression.For(...))` | Full-text search |
| `StartAtSimilarText(text, nodeTypes, count)` | Vector/semantic search |
| `Tx().AddUniqueEdgeTo(...).AddUniqueEdgeFrom(...).CommitAsync()` | Bulk edge writes |
| *(front-end)* `Mosaik.API.Query.StartAt(...).Out(...).GetAsync()/GetUIDsAsync()` | Front-end traversal |

## 12. Pitfalls

- **String literals for types/fields/edges.** Use `N.*` / `E.*` constants. A
  typo'd literal returns empty silently; a wrong constant won't compile.
- **Forgetting the front-end's 50-result default.** Lists look truncated until
  you add `.Take(n)` / `.TakeAll()`.
- **`TakeAll().GetAsync()` over a huge type.** Reading full node contents for
  thousands of nodes will time out — prefer `GetUIDsAsync()`, paginate, or emit
  only the fields you need.
- **Search before it's configured.** `StartSearch` / `StartAtSimilarText` return
  nothing until FTS / AI Search are enabled for that type+field in the admin UI.
- **One-directional reads after one-directional links.** If the connector only
  linked forward, `In(...)` finds nothing. Always link forward+reverse (see
  `curiosity-data-connector`).
- **Heavy aggregation on the request path.** Counting/scanning a large type
  inside an endpoint that's called often will stampede. Precompute in a scheduled
  task and read a snapshot (see `curiosity-scheduled-tasks`).

## 13. Reference

- **Back-end scope & endpoint examples:** `curiosity-endpoints` skill.
- **Front-end query subset & components:** `curiosity-frontend` skill.
- **Connector-side `QueryAsync`:** `curiosity-data-connector` skill.
- **Live examples in this repo:** the renderers in
  `custom-front-end/src/Views/*Renderer.cs` (front-end `Mosaik.API.Query`), the
  endpoints in `workspace-definitions/code/endpoints/`, and the snapshot task in
  `workspace-definitions/code/scheduled-tasks/`.
