---
name: curiosity-frontend
description: Use when building or editing a Curiosity Workspace custom front-end — a C#-to-JavaScript single-page app compiled with the h5 compiler, using the Tesserae UI library and the Mosaik framework. Covers node renderers (INodeRenderer), list/search views, routing + sidebar, the core components (SearchArea, Neighbors, CardContent, HubStack, GraphExplorerView, Plotly, custom chat), front-end graph queries, calling endpoints, and the build/serve/upload loop. TRIGGER when a `.cs` file targets netstandard2.0 / C# 7.2 with `<DefineConstants>H5</DefineConstants>`; uses `using Tesserae;` / `using Mosaik;` / `using static Mosaik.UI;`; implements `IComponent` / `INodeRenderer` / `INodeTableRenderer`; calls `Router.Register`, `SearchArea()`, `Neighbors(...)`, `Mosaik.API.Query`, `Mosaik.API.Endpoints.CallAsync`, `App.Sidebar.OnSidebarRebuild_*`, `UIcons.*`; or when someone asks to "build a view", "render a node", "add a page/tab/sidebar button", "custom chat UI", or "dashboard with charts". SKIP for React/Vue/Angular/Blazor and any non-h5 web app.
---

# Building a Curiosity Workspace Front-End

The front-end is a **single-page app written in C#** and compiled to JavaScript by
the **h5** compiler. It uses the **Tesserae** UI library (components, layout,
observables — no hand-written JS) and the **Mosaik** framework (search, graph
queries, node rendering, chat, admin). It targets **`netstandard2.0`** and is
limited to **C# 7.2** — modern niceties (records, switch expressions, nullable
ref types) are *not* available; write plain C# 7.2.

In this starter the app lives in `custom-front-end/` (`McpDemo.FrontEnd`,
namespace `McpDemo.FrontEnd`). You build it to a `h5/` folder and upload that to
the workspace.

## 1. Project layout & required usings

```
custom-front-end/
├── McpDemo.FrontEnd.csproj          # Sdk="h5.Target/…"; netstandard2.0; C# 7.2; DefineConstants H5
└── src/
    ├── App.cs                       # Main(): app name, routes, sidebar, init
    ├── HomeView.cs                  # the search landing page
    ├── Schema.cs                    # N (node field constants) + E (edge constants)
    ├── nodes/<Type>.cs              # per-node constants: N.Medicine.Type/Name/…
    ├── <Type>sView.cs               # per-type list/search view (IComponent)
    └── Views/<Type>Renderer.cs      # per-type detail renderer (INodeRenderer)
```

Standard usings (put these at the top of view/renderer files):
```csharp
using System;
using System.Linq;
using System.Threading.Tasks;
using Tesserae;
using static Tesserae.UI;
using Mosaik;
using Mosaik.Components;
using Mosaik.Schema;
using Mosaik.Views;
using static Mosaik.UI;
using H5;
using static H5.Core.dom;
using Node = Mosaik.Schema.Node;   // avoid the dom.Node vs Schema.Node clash
```

`N` and `E` are generated constant classes — always reference fields/edges as
`N.Medicine.Name` / `E.HasSideEffect`, never string literals.

## 2. `IComponent` — everything is a component

A component builds its tree in the constructor and returns the root element from
`Render()`:

```csharp
public class SampleComponent : IComponent
{
    private readonly IComponent _content;
    public SampleComponent() => _content = VStack().Children(Icon(UIcons.Box), TextBlock("Hello"));
    public HTMLElement Render() => _content.Render();
}
```

Components are composed and styled with a fluent API: `.S()` (stretch/fill),
`.WS()` (width-stretch), `.W(50.vw())`, `.H(50)`, `.SemiBold()`, `.TextCenter()`,
`.Class("my-css")`. Layout primitives: `VStack`, `HStack`, `Grid`, `Stack`.

**Async rendering** — render once data arrives, without blocking construction:
```csharp
_content = Defer(async () =>
{
    var nodes = await Mosaik.API.Query.StartAt(uid).Out(N.SideEffect.Type, E.HasSideEffect).TakeAll().GetAsync();
    return VStack().Children(nodes.Select(n => TextBlock(n.GetString(N.SideEffect.Name))).ToArray());
});
```
`DeferSync(observable, fn)` re-renders reactively when an observable changes.

## 3. `App.cs` — routes, sidebar, startup

```csharp
internal static class McpDemoApp
{
    private static void Main()
    {
        Admin.LazyLoad();                 // pull in the admin bundle lazily
        App.Name = "Medicine Explorer";

        Router.Register("#/medicines",    state => App.ShowDefault(new MedicinesView(state)));
        Router.Register("#/side-effects", state => App.ShowDefault(new SideEffectsView(state)));

        App.Initialize(Configure, OnLoad);
    }

    private static void Configure(App.DefaultSettings settings)
    {
        settings.HomeView = state => new HomeView(state);

        App.Sidebar.OnSidebarRebuild_BeforeFooter += (sidebar, mode, tracker) =>
        {
            if (mode == App.Sidebar.Mode.Default)
            {
                var medicines = new SidebarButton("medicine", UIcons.Document, "Medicines")
                    .OnClick(() => Router.Navigate("#/medicines"));
                tracker.Add(() => medicines.IsSelected = window.location.hash.Contains("#/medicines"));
                sidebar.AddContent(medicines);
            }
        };
    }

    private static void OnLoad() { }
}
```

- `Router.Register(hash, state => …)` maps a URL hash to a view; `state` carries
  query parameters. `App.ShowDefault(component)` renders it in the content area.
- The sidebar is customised through `OnSidebarRebuild_BeforeFooter` /
  `_AfterHeader` etc. — `switch` on `mode` (`Default` / `UserPreferences` /
  `AdminSettings`), add `SidebarButton`s, and register a `tracker.Add(...)` to
  drive the selected state from the current hash.

## 4. List / search views (`IComponent`)

A typed list page is a `HubStack` + a `SearchArea` pre-filtered to one node type:

```csharp
internal class MedicinesView : IComponent
{
    private readonly IComponent _container;
    public MedicinesView(Parameters state)
    {
        _container = HubStack(HubTitle("Medicines", "#/medicines"), DefaultRoutes.Home)
            .Section(CreateView().S(), grow: true);
    }
    private static IComponent CreateView() =>
        SearchArea()
            .WithFacets()
            .OnSearch(s => s.SetBeforeTypesFacet(N.Medicine.Type))   // restrict to one type
            .Renderer(r => r.Table())                               // table layout (or default cards)
            .S();
    public HTMLElement Render() => _container.Render();
}
```

`SearchArea` is the workhorse: search box + facet bar + infinite-scroll results,
wired to the workspace search API. Customise via `.OnSearch(...)`:
- `.SetBeforeTypesFacet(type)` — pre-filter to a type.
- `.WithTargetUIDs(uids).WithSortMode(SortModeEnum.TargetQueryOrder)` — order
  results by externally computed scores (e.g. similarity from an endpoint).
- `.WithTargetQuery(Mosaik.API.Query…)` — restrict to a traversal.
Replace the result card entirely with
`.Renderer(r => r.WithCustomizedRenderer((sh, rr) => MyCard(sh, rr)))`.

## 5. Node renderers (`INodeRenderer`)

Implement `INodeRenderer` (auto-discovered by Mosaik) to control how a node type
is shown everywhere — search cards, previews, full pages. Add
`INodeTableRenderer` for table columns. This is the most important front-end
pattern. The metadata (`INodeStyle`) plus three render methods:

```csharp
public class MedicineRenderer : INodeRenderer, INodeTableRenderer
{
    public string NodeType    => N.Medicine.Type;
    public string DisplayName => "Medicine";
    public string LabelField  => N.Medicine.Name;
    public string Color       => "#2d7dd2";
    public UIcons Icon        => UIcons.Document;        // must exist — see §9

    public string[] TableColumns => new[] { "Name", "TherapeuticClass" };
    public void FillTableRow(Node node, Dictionary<string, IComponent> columns)
    {
        columns["Name"]             = TextBlock(node.GetString(N.Medicine.Name)).SemiBold();
        columns["TherapeuticClass"] = TextBlock(node.GetString(N.Medicine.TherapeuticClass));
    }

    public CardContent CompactView(Node node)                 => CardContent(Header(this, node), null);
    public async Task<CardContent> PreviewAsync(Node node, Parameters state) => CardContent(Header(this, node), CreateView(node, state));
    public async Task<IComponent> ViewAsync(Node node, Parameters state)     => (await PreviewAsync(node, state)).Merge();

    private IComponent CreateView(Node node, Parameters state) =>
        Pivot().S()
            .Pivot("overview",  PivotTitle("Overview"),       () => RenderOverview(node))
            .Pivot("effects",   PivotTitle("Side Effects"),   () => RenderSideEffects(node))
            .Pivot("graph",     PivotTitle("Graph"),          () => RenderGraph(node));

    private IComponent RenderOverview(Node node) =>
        VStack().S().Children(
            Label("Name").WS().Inline().AutoWidth().SetContent(TextBlock(node.GetString(N.Medicine.Name))),
            Label("Therapeutic Class").WS().Inline().AutoWidth().SetContent(TextBlock(node.GetString(N.Medicine.TherapeuticClass))));

    private IComponent RenderSideEffects(Node node) =>
        Neighbors(() => Mosaik.API.Query.StartAt(node.UID).Out(N.SideEffect.Type, E.HasSideEffect).TakeAll().GetUIDsAsync(),
                  new[] { N.SideEffect.Type }, showSearchBox: true, facetDisplay: FacetDisplayOptions.Visible).S();

    private IComponent RenderGraph(Node node) =>
        Defer(async () =>
        {
            var r = await Mosaik.API.Query.StartAt(node.UID).Out().TakeAll().GetUIDsAsync();
            return GraphExplorerView.ComponentFor(enableInteraction: true, uids: r.UIDs.Append(node.UID).ToArray()).S();
        }).S();
}
```

- `CompactView` → the card in result lists. `PreviewAsync` → the hover/side
  preview. `ViewAsync` → the full page (merges the preview). Build the body once
  in `CreateView` and reuse it.
- Organise detail content with `Pivot().S().Pivot(key, PivotTitle(t), () => …)`
  tabs; lazy-render heavy tabs (graph) inside `Defer`.

## 6. The component toolbox

| Component | Use |
|---|---|
| `CardContent(Header(this, node), body)` | Card wrapper used by renderers + search results. |
| `Neighbors(query, types, showSearchBox, facetDisplay)` | List of related nodes (with optional search/facets). Pass a `Mosaik.API.Query` lambda or `(uid, type, edge)`. |
| `NeighborsLinks(uid, type, edge)` | Clickable chips to related nodes (icon + label, opens preview). |
| `HubStack(HubTitle("Title", "#/route"), parentRoute).Section(body, grow: true)` | Standard titled page shell. |
| `SearchArea()` | Search box + facets + results (see §4). |
| `GraphExplorerView.ComponentFor(enableInteraction, uids)` | Static/interactive graph view of UIDs. |
| `Plotly(Plot.traces(...), Plot.layout(...))` | Charts for dashboards (strongly-typed Plotly wrapper). |
| `FileView(uid)` | Inline file preview. |
| `DocumentFromField(node, field)` | Render a parsed-NLP document with tokens/entities. |
| `IFrameFromHTML(html, allowScripts:false)` / `IFrameFromURL(url)` | Sandboxed inline HTML / external page. |

## 7. Calling endpoints from the front-end

Auth is automatic from the logged-in user. See `curiosity-endpoints` for the
server side.
```csharp
var stats = await Mosaik.API.Endpoints.CallAsync<StatsResponse>("stats");
var page  = await Mosaik.API.Endpoints.CallAsync<EmitResult>("medicines", new { Page = 0 });
// similarity scores to re-order a SearchArea:
var scores = await Mosaik.API.Endpoints.CallAsync<Dictionary<UID128, float>>("suggest-similar", node.UID);
var ordered = scores.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).ToArray();
searchArea.OnSearch(s => s.SetBeforeTypesFacet(N.Medicine.Type).WithTargetUIDs(ordered).WithSortMode(SortModeEnum.TargetQueryOrder));
```
For front-end graph traversal (`Mosaik.API.Query`), see `curiosity-graph-queries`
§10. Default result cap is 50 — add `.Take(n)` / `.TakeAll()`.

## 8. Custom chat UI

The default chat can be swapped for a customised one. Wire endpoints via
`ChatEndpoints`, render with `ChatView`, then customise pieces:
```csharp
var endpoints = new ChatEndpoints { PostMessage = PostSupportMessage };   // your endpoint
var chatView  = ChatView(endpoints, new Parameters());
chatView.WithCustomHeader(CreateHeader)
        .WithCustomExamples(CreateExamples)
        .WithCustomMessageRenderer(RenderMessage)
        .WithMessageActions(RenderActions);
```
`ChatEndpoints` lets you override `NewChat`, `PostMessage`, `ReplaceMessage`,
`ListTools`, `ListChats`. The `PostMessage` impl typically calls your custom
`post-message` endpoint (passing chat context + enabled tool UIDs). See
`curiosity-endpoints` §4 and `curiosity-chat-ai-tools` §3.

## 9. UIcons — never guess an icon name

The h5/Tesserae compiler **fails hard** if a `UIcons.*` value doesn't exist. There
are 4,906 valid names in `docs/UIcons.txt`. Before using one, grep it:
```bash
grep -i "medicine" docs/UIcons.txt
```
Pick an exact match. Safe fallbacks that always exist: `Document`, `ObjFile`,
`Layers`, `TriangleWarning`.

## 10. Build, serve, upload

```bash
# one-time tools
dotnet tool update --global h5-compiler
dotnet tool update --global Curiosity.CLI

# build (output → custom-front-end/bin/<Config>/netstandard2.0/h5/)
dotnet build custom-front-end/McpDemo.FrontEnd.csproj -c Release

# live-debug against a running workspace (rebuild → refresh browser)
curiosity-cli serve -s http://localhost:8080 -p custom-front-end/bin/Debug/netstandard2.0/h5 -port 5000
#   then allow the dev origin on the workspace:  MSK_CORS=http://localhost:5000

# deploy
curiosity-cli upload-front-end -s http://localhost:8080/ -t $INTERFACE_UPLOAD_TOKEN -p custom-front-end/bin/Release/netstandard2.0/h5/
```
The `run-demo` / `upload-front-end` scripts wrap the build+upload.

## 11. Pitfalls

- **Using C# 8+ features** — h5 is C# 7.2. No records, no `switch` expressions,
  no nullable-ref annotations, no target-typed `new`. The compiler error can be
  cryptic; suspect language level first.
- **Guessing a `UIcons` name** — hard compile failure. Grep `docs/UIcons.txt`.
- **String literals for `N`/`E`** — use the generated constants.
- **`TakeAll().GetAsync()` on a big type from the UI** — times out; prefer
  `GetUIDsAsync()`, paginate, or feed a `Neighbors` lazily.
- **Not stretching** — forgetting `.S()` / `grow: true` leaves content collapsed;
  most container patterns expect a stretch.
- **Blocking instead of `Defer`** — do async data loads inside `Defer(async …)`,
  not in the constructor.
- **`Node` ambiguity** — add `using Node = Mosaik.Schema.Node;` or `dom.Node`
  collides.

## 12. Reference

- **Front-end graph queries:** `curiosity-graph-queries` skill (§10).
- **Endpoints the UI calls / custom chat server side:** `curiosity-endpoints`.
- **Chat tools:** `curiosity-chat-ai-tools`.
- **Runnable recipe gallery in this repo:** `recipes/frontend/` — HelloWorld,
  SearchArea, Pivot, custom node renderer, NeighborsGraph, Dashboard, custom
  chat, sidebar, user preferences. Copy a recipe folder as a starting point.
- **Live examples:** `custom-front-end/src/App.cs`,
  `custom-front-end/src/MedicinesView.cs`,
  `custom-front-end/src/Views/MedicineRenderer.cs`.
