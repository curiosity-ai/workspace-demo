# Custom Front-End

The front-end is a C# SPA compiled to JavaScript using the h5 compiler. It targets netstandard2.0 with C# 7.2.

## Build

```bash
dotnet build custom-front-end/McpDemo.FrontEnd.csproj -c Release
```

Output goes to `custom-front-end/bin/Release/netstandard2.0/h5/`.

## Upload

```bash
curiosity-cli upload-front-end \
  -s http://localhost:8080/ \
  -t $INTERFACE_UPLOAD_TOKEN \
  -p custom-front-end/bin/Release/netstandard2.0/h5
```

Or use the CLI:
```bash
dotnet run --project cli/McpDemo.Cli.csproj -- upload-front-end
```

## Structure

```
custom-front-end/src/
├── App.cs                  # Entry point: routes, sidebar, workspace name
├── HomeView.cs             # Home page with search
├── Schema.cs               # Orchestrator: N (node constants) + E (edge constants)
├── nodes/                  # Per-node field constants (partial class N)
│   ├── DemoItem.cs
│   └── DemoItemDetails.cs
├── *View.cs                # Per-node list views (search + table)
│   ├── DemoItemsView.cs
│   └── DemoItemDetailssView.cs
└── Views/                  # Per-node detail renderers
    ├── DemoItemRenderer.cs
    └── DemoItemDetailsRenderer.cs
```

## Key patterns

- **Views** implement `IComponent` and use `HubStack` + `SearchArea`
- **Renderers** implement `INodeRenderer` + `INodeTableRenderer` — auto-discovered by Mosaik
- **Pivot tabs**: `Pivot().S().Pivot("id", PivotTitle("Label"), () => RenderMethod(node))`
- **Neighbor queries**: `Neighbors(() => Mosaik.API.Query.StartAt(uid).Out(type, edge).TakeAll().GetUIDsAsync(), ...)`
- **Graph view**: `GraphExplorerView.ComponentFor(enableInteraction: true, uids: ...)`

## Regenerating with the generator

`App.cs`, `HomeView.cs`, and `Schema.cs` are always regenerated. Per-node files (`nodes/`, `Views/`, `*View.cs`) respect the `overwrite` flag in `generator.json`.

## Required imports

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
