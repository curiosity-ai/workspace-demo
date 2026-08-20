---
name: curiosity-endpoints
description: Use when writing or editing a Curiosity Workspace custom endpoint — a C# script under `workspace-definitions/code/endpoints/*.cs` that runs inside the workspace runtime, has direct access to the graph (`Graph`, `Q()`), the LLM (`ChatAI`), the request `Body`/`CurrentUser`, and returns a value that becomes the HTTP response. This is where REST business logic lives. TRIGGER when a `.cs` file starts with `[endpoint: Curiosity.Endpoints.Path(...)]` / `[endpoint: Curiosity.Endpoints.AccessMode(...)]`; when code uses the endpoint globals `Body`, `Q()`, `Graph`, `CurrentUser`, `RunEndpointAsync<T>(...)`, `ChatAI.GetCompletionAsync(...)`; when someone asks to "add an endpoint", "expose an API", "build business logic", "paginate/search results over HTTP", or "call an endpoint from the front-end/connector". SKIP for ASP.NET/Express/FastAPI controllers in a normal web app, and for the data connector (that's `curiosity-data-connector`).
---

# Building Curiosity Workspace Endpoints

A **custom endpoint** is a hosted C# function inside your workspace that handles
requests for a URL, runs some logic against the graph / LLM, and returns a
response. It's where you put server-side business logic that the front-end (or an
external caller) invokes. Endpoints have direct, in-process access to the graph
database, NLP models, and generative AI — no network hop.

In this starter, endpoints live as `.cs` files under
`workspace-definitions/code/endpoints/` and are uploaded with
`curiosity-cli import-workspace-definitions` (the `run-demo` / `upload-endpoints`
scripts do this). You can also create/edit them live in **Management →
Endpoints**.

## 1. Anatomy of an endpoint file

A header block of `[endpoint: ...]` attributes, then the body. **The value you
`return` is the response.** No method, no class wrapper required — the file *is*
the function body (top-level statements). You may declare helper `class`es in the
same file.

```csharp
[endpoint: Curiosity.Endpoints.Path("hello")]
[endpoint: Curiosity.Endpoints.AccessMode("AllUsers")]

return $"Hello from the Medicine Explorer — {DateTimeOffset.UtcNow:u}";
```

### Header attributes

| Attribute | Purpose |
|---|---|
| `Curiosity.Endpoints.Path("a/b/c")` | **Required.** URL path. Slashes make a hierarchy (and let endpoint tokens be scoped to a path). |
| `Curiosity.Endpoints.AccessMode("Unrestricted"\|"AllUsers"\|"AdminOnly")` | Who may call it. `Unrestricted` = no auth (GET+POST); `AllUsers` = any logged-in user; `AdminOnly` = admins only. |
| `Curiosity.Endpoints.CacheFor(seconds)` | Cache the result for N seconds. `0` = always recompute. Good for expensive read-only aggregates. |
| `Curiosity.Endpoints.ReadOnly` | Run in read-only mode (can also run on read-only replicas). Use for endpoints that never mutate data. |
| `Curiosity.Endpoints.SyncWithRequest` | Run synchronously with the request (good for short calls / external callers). Omit for **pooling** mode (long-running background execution that won't time out). |
| `Curiosity.Endpoints.EnableMonitoring` | Track metrics/exceptions for this endpoint. |
| `Curiosity.Endpoints.AccessGroup("uid")` | Restrict to an access group. |
| `Curiosity.Endpoints.ForAdmins` | Shorthand for `AccessMode("AdminOnly")`. |
| `Curiosity.Endpoints.Unauthenticated` | Shorthand for unrestricted access — only applies when no explicit `AccessMode` is set. |

**Sync vs pooling:** sync returns the value directly. Pooling endpoints that take
more than a few seconds reply `202 Accepted` with an `MSK-ENDPOINT-KEY` header;
the caller retries until it gets the final `200`. Use pooling for heavy work;
relay progress with `await RelayStatusAsync("…")`.

## 2. The global scope

These objects and methods are available directly in any endpoint body:

```csharp
// Global objects
Graph Graph;                         // the graph database
ILogger Logger;                      // write to application logs
string Body;                         // request body (if any)
IReadOnlyDictionary<string, StringValues> Headers;  // request headers
ChatAI ChatAI;                       // generative-AI helper (LLM completions, chat)
AgentAI AgentAI;                     // run workspace agents
QueryTracker Tracker;                // endpoint statistics
CancellationToken CancellationToken; // request cancellation
UID128 CurrentUser;                  // the calling user (IsNull() if unauthenticated)
UID128 CurrentEndpointUID;           // the endpoint whose code is running

// Methods
IQuery Query();  IQuery Q();          // start a graph query (see curiosity-graph-queries)
Task<T> RunEndpointAsync<T>(EndpointUID endpointName, string body = null, UID128? user = null, bool? runAsAdmin = null, bool propagateStatus = true, IReadOnlyDictionary<string, StringValues> headers = null, CancellationToken ct = default) where T : class;
Task<T> RunEndpointOnPrimaryAsync<T>(...); // same, forced onto the primary server
Task<string> GetSecretAsync(SecretUID secret);  // read a stored secret, e.g. GetSecretAsync(Secrets.MyApiKey)
HttpClient CreateHttpClient();        // pooled HttpClient for outbound calls
Task    RelayStatusAsync(string message);  // relay progress to a pooling caller / front-end
string  GetDownloadTokenForFile(UID128 fileUID, TimeSpan validity);

// Response helpers (return these to control the HTTP status)
EndpointResponse Ok(...); BadRequest(...); NotFound(...); Unauthorized(...); Forbid(...); Redirect(...);
EndpointResponse StatusCode(HttpStatusCode code, object content);
```

Returning text: just `return "some string";`. Returning JSON: `return` any
object/record and it's serialized. Parse a JSON request with
`Body.FromJson<T>()`.

## 3. Worked patterns

**Echo the request body** (auth required):
```csharp
[endpoint: Curiosity.Endpoints.Path("replay")]
[endpoint: Curiosity.Endpoints.AccessMode("AllUsers")]
return $"You sent: {(Body ?? "Nothing")}";
```

**Typed JSON in / out:**
```csharp
[endpoint: Curiosity.Endpoints.Path("sum-values")]
[endpoint: Curiosity.Endpoints.AccessMode("AllUsers")]

class SumRequest  { public int A { get; set; } public int B { get; set; } }
class SumResponse { public int Value { get; set; } public string Error { get; set; } }

try   { var r = Body.FromJson<SumRequest>(); return new SumResponse { Value = r.A + r.B }; }
catch (Exception e) { return new SumResponse { Error = e.Message }; }
```

**Paginate a node type** (read-only):
```csharp
[endpoint: Curiosity.Endpoints.Path("medicines")]
[endpoint: Curiosity.Endpoints.AccessMode("AllUsers")]
[endpoint: Curiosity.Endpoints.ReadOnly]

class PageRequest { public int Page { get; set; } }
const int pageSize = 50;
var request = Body.FromJson<PageRequest>();
return Q().StartAt(N.Medicine.Type).Skip(request.Page * pageSize).Take(pageSize).Emit();
```

**Full-text search** (FTS must be enabled on the type/field):
```csharp
class SearchRequest { public string Query { get; set; } public int Page { get; set; } }
const int pageSize = 50;
var request = Body.FromJson<SearchRequest>();
return Q().StartSearch(N.Medicine.Type, N.Medicine.Name,
                       SearchExpression.For(SearchToken.StartsWith(request.Query), request.Query))
          .Skip(request.Page * pageSize).Take(pageSize).Emit();
```

**Semantic similarity** (AI Search must be enabled). `EmitWithScores()` returns a
`Dictionary<UID128, float>` the front-end can sort a `SearchArea` by:
```csharp
class SimilarRequest { public string Query { get; set; } }
var request = Body.FromJson<SimilarRequest>();
return Q().StartAtSimilarText(request.Query, nodeTypes: new[] { N.Medicine.Type }, count: 50).EmitWithScores();
```

**"More like this" (the Similarity Engine)** — rank items similar to a given
*node* by fusing a vector signal with graph signals:
`Q().StartAt(seedUID).ToSimilarity(o => …).AddSignal(…).Fuse(…).AddRule(…).ExecuteAsync(CancellationToken)`,
then map `result.Scores`. Full API in the `curiosity-graph-queries` skill; live
example in `workspace-definitions/code/endpoints/medicine-similar.cs`.

**Call the LLM** (configure an AI provider / API token first):
```csharp
var prompts = new List<ChatMessage>
{
    new ChatMessage { AuthorRole = AuthorRole.System, Content = "You are a careful pharmacology assistant." },
    new ChatMessage { AuthorRole = AuthorRole.User,   Content = Body }
};
return await ChatAI.GetCompletionAsync(CurrentUser, prompts, maxTokens: 1000);
```

**Long-running with progress** (pooling — omit `SyncWithRequest`):
```csharp
[endpoint: Curiosity.Endpoints.Path("reindex")]
[endpoint: Curiosity.Endpoints.AccessMode("AdminOnly")]
for (int i = 0; i < 100; i++) { await RelayStatusAsync($"Working… {i}%"); await Task.Delay(100); }
return "Done";
```

**Reuse logic by calling another endpoint:**
```csharp
return await RunEndpointAsync<string>(Endpoints.Hello.Path);
```

## 4. Custom chat endpoints

To build a bespoke chat (custom system prompt, context, tools) you implement a
`post-message` endpoint that appends the user message and triggers the LLM, plus
small `get-context` / `set-context` endpoints. The front-end wires these via
`ChatEndpoints` (see `curiosity-frontend`).

```csharp
// post-message
var request = Body.FromJson<ChatMessageRequest>();
var systemPrompt = $"You are an assistant specialised in {request.Context.Topic}.";
var messageUID   = await ChatAI.AddUserMessageAsync(request.ChatUID, CurrentUser, request.Message);
await ChatAI.TriggerChatAsync(request.ChatUID, CurrentUser, messageUID,
                              enabledTools: request.Tools, systemPrompt: systemPrompt);

public class ChatMessageRequest
{
    public string Message { get; set; }
    public UID128 ChatUID { get; set; }
    public UID128[] Tools { get; set; }
    public ChatContext Context { get; set; }
}
public class ChatContext { public string Topic { get; set; } }
```

Context is just a node you read/write — e.g.
`await Graph.GetOrAddLockedAsync(N.ChatContext.Type, chatUID.ToString())`, set a
field, `await Graph.CommitAsync(node)`. Connect tools to the chat by passing
their UIDs in `enabledTools` (see `curiosity-chat-ai-tools`).

## 5. Calling endpoints

**From the front-end** (auth is automatic from the logged-in user):
```csharp
var hello = await Mosaik.API.Endpoints.CallAsync<string>("hello");
var page  = await Mosaik.API.Endpoints.CallAsync<EmitResult>("medicines", new { Page = 0 });
// pooling with status relayed from RelayStatusAsync:
var done  = await Mosaik.API.Endpoints.CallWithStatusAsync<string>("reindex");
```

**From a data connector** (needs an endpoint token):
```csharp
var client = new EndpointsClient("http://localhost:8080/", endpointToken);
var sum    = await client.CallAsync<SumRequest, SumResponse>("sum-values", new SumRequest { A = 10, B = 25 });
```

**Via curl** — unauthenticated vs token-scoped:
```bash
# Unrestricted:
curl -X POST http://localhost:8080/api/endpoints/external/hello
# Requires auth (Bearer token from Management → Endpoints → key icon):
curl -X POST -H "Authorization: Bearer <TOKEN>" --data "ping" http://localhost:8080/api/endpoints/token/run/replay
```

## 6. Security — read before editing

- **Never silently relax `AccessMode`.** Downgrading an `AdminOnly` /`AllUsers`
  endpoint to `Unrestricted` exposes it to the public internet. If a change needs
  that, call it out explicitly.
- **Validate `Body`.** It's attacker-controlled. `try/catch` the `FromJson<T>()`
  and check inputs.
- **Mark read-only endpoints `ReadOnly`.** It lets them run on replicas and
  documents intent.
- **`CurrentUser.IsNull()`** means an unauthenticated caller (only possible on
  `Unrestricted`). Branch on it when the logic is user-specific.

## 7. Pitfalls

- **Forgetting the `Path` attribute** — the file won't register as an endpoint.
- **Heavy aggregation on a hot, sync endpoint** — counting/scanning a large type
  on every request stampedes. Precompute in a scheduled task and read a snapshot
  (`curiosity-scheduled-tasks`), or use `CacheFor(...)`.
- **`async` / `await`** — endpoints are async; `await` graph/LLM calls, don't
  block on `.Result` / `.Wait()`.
- **String literals for types/fields** — use the generated `N.*` / `E.*`
  constants (see `curiosity-graph-queries`).
- **Returning plain text that starts/ends with `"`** — the response is sent as-is;
  prefer returning a typed object for JSON so quoting is unambiguous.

## 8. Reference

- **Query chain (`Q()`):** `curiosity-graph-queries` skill.
- **Scheduled tasks / snapshot caching:** `curiosity-scheduled-tasks` skill.
- **Chat-AI tools used from endpoints:** `curiosity-chat-ai-tools` skill.
- **Calling endpoints + custom chat from the UI:** `curiosity-frontend` skill.
- **Live examples in this repo:** `workspace-definitions/code/endpoints/`.
