---
name: curiosity-chat-ai-tools
description: Use when writing or editing a Curiosity Workspace ChatAI tool — a C# script under `workspace-definitions/code/chat-ai-tools/*.cs` that exposes a function the in-product LLM can call during a chat (tool/function calling). The tool reads the graph via a `ToolScope`, returns JSON for the model, and can attach evidence snippets. TRIGGER when a `.cs` file starts with `[tools: Curiosity.ChatAITools.UID(...)]` / `[tools: Curiosity.ChatAITools.DisplayName(...)]` / `[tools: Curiosity.ChatAITools.Description(...)]`; when code defines a class with a `[Tool("…")]` method whose first parameter is `ToolScope scope` and whose other parameters carry `[Parameter("…", required: …)]`; when someone asks to "give the AI/chat a tool", "let the LLM look up X", "add a function the model can call", "RAG over the graph", or "agent tool". SKIP for the data connector, plain endpoints (`curiosity-endpoints`), and external MCP tool servers.
---

# Building Curiosity Workspace ChatAI Tools

A **ChatAI tool** lets the workspace's LLM call into your graph during a chat
(LLM "function calling"). The model decides when to invoke it, passes typed
arguments, and gets back a string (almost always JSON) it can reason over. Tools
are how you ground the chat in *your* data — look up a node, fetch its
relationships, search, summarise — instead of letting the model hallucinate.

In this starter, tool files live under
`workspace-definitions/code/chat-ai-tools/` and upload with the rest of the
workspace definitions (`run-demo` / `upload-endpoints`). You can also create/edit
them live in **Management → ChatAI Tools**.

> These are **user-scripted** tools (graph nodes you author + upload). They're
> distinct from the product's **built-in** tools (introspect/search/etc. shipped
> inside the workspace). You author the former; you only *enable* the latter.

## 1. Anatomy of a tool file

A `[tools: ...]` header, a class with one or more `[Tool]` methods, then
`return new <ClassName>();`.

```csharp
[tools: Curiosity.ChatAITools.UID("FindMedicines1111111111")]
[tools: Curiosity.ChatAITools.DisplayName("Find medicines")]
[tools: Curiosity.ChatAITools.Description("Search medicines by name or therapeutic class and return their side effects and indications.")]
[tools: Curiosity.ChatAITools.Icon("fi-rr-medicine")]
[tools: Curiosity.ChatAITools.AccessMode("AllUsers")]

public class FindMedicinesTool
{
    [Tool("Search medicines by a free-text query. Returns up to 'limit' medicines with their therapeutic class, side effects and indications.")]
    public static async Task<string> Find(ToolScope scope,
        [Parameter("Free-text query, e.g. a medicine name or therapeutic class.", required: true)] string query,
        [Parameter("Maximum number of medicines to return.", required: false)] int limit = 5)
    {
        scope.SetToolCallDisplayName($"Searching medicines for \"{query}\"");

        var medicines = scope.Q()
            .StartAt(N.Medicine.Type)
            .Where(n => (n.GetString(N.Medicine.Name) ?? "").ToLowerInvariant().Contains(query.ToLowerInvariant())
                     || (n.GetString(N.Medicine.TherapeuticClass) ?? "").ToLowerInvariant().Contains(query.ToLowerInvariant()))
            .Take(limit)
            .AsEnumerable()
            .ToList();

        var result = medicines.Select(m => new
        {
            uid              = m.UID.ToString(),
            name             = m.GetString(N.Medicine.Name),
            therapeuticClass = m.GetString(N.Medicine.TherapeuticClass),
            sideEffects = scope.Q().StartAt(m.UID).Out(N.SideEffect.Type, E.HasSideEffect)
                               .Take(25).AsEnumerable().Select(s => s.GetString(N.SideEffect.Name)).ToList(),
            indications = scope.Q().StartAt(m.UID).Out(N.Indication.Type, E.HasIndication)
                               .Take(25).AsEnumerable().Select(i => i.GetString(N.Indication.Name)).ToList(),
        }).ToList();

        return result.ToJson();
    }
}

return new FindMedicinesTool();
```

### Header attributes

| Attribute | Purpose |
|---|---|
| `Curiosity.ChatAITools.UID("…")` | **Required.** Stable 22-char base58 `UID128` — the chat references the tool by this. Must round-trip (`UID128.Parse(s).ToString() == s`); reuse forever. |
| `Curiosity.ChatAITools.DisplayName("…")` | Shown in the UI tool list / tool-call chip. |
| `Curiosity.ChatAITools.Description("…")` | **The model reads this.** Describe *what it does and when to use it* — this drives tool selection. |
| `Curiosity.ChatAITools.Icon("fi-rr-…")` | Optional Flaticon-uicons name for the UI. |
| `Curiosity.ChatAITools.AccessMode("Unrestricted"\|"AllUsers"\|"AdminOnly")` | Who can use the tool. |

### Method & parameter contract

- One class, one or more `[Tool("description")]` methods. Methods may be `static`
  or instance; either way the file ends with `return new <ClassName>();`.
- **First parameter is always `ToolScope scope`.**
- Every other parameter gets `[Parameter("description", required: true|false)]`.
  Optional parameters take C# defaults (`int limit = 5`). The descriptions are
  sent to the model — write them like you're prompting it.
- **Return a `string`** — almost always JSON. `obj.ToJson()` is the idiom. Keep it
  compact and *budgeted*: truncate long text fields, cap linked-list sizes (e.g.
  25), so you don't blow the model's context.

## 2. The `ToolScope`

| Member | Purpose |
|---|---|
| `scope.Graph` | Direct graph access (`scope.Graph.Get(uid)`, `HasNodeOfType`, …). |
| `scope.Q()` / `scope.Query()` | Start a graph query (see `curiosity-graph-queries`). |
| `scope.ChatAI` / `scope.AgentAI` | Call the LLM / agents from inside the tool. |
| `scope.CurrentUser` | Calling user `UID128`. |
| `scope.CurrentChat` / `scope.TaskUID` | The chat / task this call belongs to. |
| `scope.CancellationToken` | Cancellation. |
| `scope.Logger` | Logging. |
| `scope.GetHttpClient()` | Pooled `HttpClient` for outbound calls. |
| `scope.SetToolCallDisplayName("…")` | Live label for the tool-call chip in the UI. |
| `scope.AddSnippet(uid, text, label, labelTitle, …)` | Attach an **evidence snippet** to the answer (clickable citation). Returns a snippet id you can include in the JSON. |
| `scope.StoreContext<T>(name, value)` / `scope.TryGetContext<T>(name, out value)` | Persist/read per-chat context across tool calls. |
| `scope.GetOrCreateContext<T>(name, factory)` | Read per-chat context, creating it on first use. |
| `scope.CurrentToolUID` | UID of the tool being executed. |
| `scope.GetSecretAsync(Secrets.X)` | Read a stored workspace secret (Manage / Configure / Secrets). Never hard-code a credential; every read is audited. |
| `scope.SetProgress(name, progress, stage)` / `scope.SetProgressDone(name)` | Report progress for a long-running tool call. |
| `scope.StoreUserFileAsync(fileName, contentType, source, stream)` | Attach a generated file to the chat. |
| `scope.RunEndpointAsync<T>(Endpoints.X.Path, …)` | Reuse an existing endpoint's logic. |
| `scope.RunToolAsync<T>(toolUID, functionName, argumentsJson)` | Call another tool; pair with `scope.ReportNestedToolCall(...)`. |

**Grounding pattern** — return data *and* a citation:
```csharp
var node = scope.Graph.Get(uid);
var snippetId = scope.AddSnippet(uid: uid,
    text: (node.GetString(N.Medicine.Name) ?? "") + " — " + node.GetString(N.Medicine.TherapeuticClass),
    label: node.GetString(N.Medicine.Name), labelTitle: "Medicine");
return new { uid = uid.ToString(), snippetId, /* … */ }.ToJson();
```

## 3. Connecting tools to a chat

A tool only fires if it's **enabled** for the chat. From a front-end chat view or
a custom `post-message` endpoint, pass the tool UIDs:

```csharp
// front-end
Mosaik.API.ChatAI.PostMessage(chatUID, message,
    useTools: new UID128[] { (UID128)"FindMedicines1111111111" },
    cancellationToken: ct);

// custom post-message endpoint
await ChatAI.TriggerChatAsync(chatUID, CurrentUser, messageUID,
    enabledTools: new[] { UID128.Parse("FindMedicines1111111111") });
```

The UID **must** match the tool file's `Curiosity.ChatAITools.UID`. (Admins can
also enable a tool for the default chat in the admin UI.)

## 4. Writing tools the model uses well

- **Description = the contract with the model.** State purpose, when to call, and
  what it returns. Vague descriptions → the tool never gets picked, or gets
  misused.
- **Narrow, composable tools beat one giant tool.** "look up a medicine",
  "find similar", "list side effects" — let the model chain them.
- **Return structured JSON, budgeted.** IDs/UIDs so the model can follow up;
  truncated text; capped lists. Include a UID in the result so a follow-up tool
  call can target the node.
- **Be deterministic and side-effect-light.** A tool the model may call several
  times should be read-mostly. If it writes, make it idempotent.
- **`SetToolCallDisplayName`** for a readable trace of what the model did.

## 5. Pitfalls

- **Forgetting `return new <ClassName>();`** — the file won't register as a tool.
- **Non-round-tripping UID** — mint a real `UID128`; a bad UID can't be enabled.
- **Unbudgeted output** — dumping full node text for 200 nodes wastes the model's
  context and the user's tokens. Truncate and cap.
- **Missing `ToolScope scope` first parameter**, or missing `[Parameter(...)]` on
  arguments — the tool won't bind / the model gets no argument hints.
- **Leaking secrets/PII into the JSON** — the result goes to the LLM. Return only
  what the answer needs.

## 6. Reference

- **Query chain (`scope.Q()`):** `curiosity-graph-queries` skill.
- **Custom chat endpoints that enable tools:** `curiosity-endpoints` skill.
- **Wiring tools into a front-end chat:** `curiosity-frontend` skill.
- **Live example in this repo:** `workspace-definitions/code/chat-ai-tools/`.
