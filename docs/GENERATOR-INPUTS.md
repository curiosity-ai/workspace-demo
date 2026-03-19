# Inputs for Project Generator

These are the minimum questions your future script should ask:

1. Workspace name
2. Node types
3. For each node type: key field + properties
4. Edge types (from, to, forward name, backward name)
5. Seed strategy (inline sample, CSV, JSON, API)
6. Front-end landing view (list/search/card fields)
7. Endpoints to generate (name + input/output)
8. Tokens available now:
   - API token
   - Interface upload token (optional)
9. AI integration enabled? (yes/no)
   - if yes: provider + required API key variable names

## generator.json Node Fields

| Field             | Type    | Default       | Description                                               |
|-------------------|---------|---------------|-----------------------------------------------------------|
| `name`            | string  | **required**  | PascalCase node type name                                 |
| `keyField`        | string  | `"Id"`        | Name of the key property                                  |
| `overwrite`       | bool    | `false`       | If `true`, regeneration replaces existing per-node files   |
| `properties`      | array   | `[]`          | List of `{ name, type }` property definitions              |
| `generatePreview` | bool?   | `true`        | If `false`, node preview panel shows header only (no tabs) |
| `displayName`     | string? | *from name*   | Human-readable name (auto-derived from PascalCase)         |
| `color`           | string? | *from palette*| Hex color for the node type in the UI                      |
| `icon`            | string? | `"Document"`  | UIcons icon name for sidebar/renderer                      |
| `sidebar`         | bool    | `false`       | If `true`, adds a sidebar button for this node type        |

## Generated Files

The generator emits code into:

### Always regenerated (orchestrator files)
- `data-connector/src/Schema.cs`
- `data-connector/src/SeedData.cs`
- `data-connector/src/Program.cs`
- `custom-front-end/src/Schema.cs` (includes `N` and `E` classes)
- `custom-front-end/src/HomeView.cs`
- `custom-front-end/src/App.cs` (routes + sidebar)

### Per-node files (respect `overwrite` flag)
- `data-connector/src/nodes/{Node}.cs`
- `data-connector/src/seed/{Node}Seed.cs`
- `custom-front-end/src/nodes/{Node}.cs`
- `custom-front-end/src/{Nodes}View.cs` (list view)
- `custom-front-end/src/Views/{Node}Renderer.cs` (detail renderer)

## Customization Boundaries

Per-node files (views, renderers, seeds, schemas) respect the `overwrite` flag:
- Set `overwrite: true` during initial development to let the generator manage all files.
- Set `overwrite: false` once you customise a file — the generator will skip it on re-run.

This means custom code (extra tabs, custom search renderers, pipeline logic) lives safely
in per-node files that won't be touched after you flip the flag.
