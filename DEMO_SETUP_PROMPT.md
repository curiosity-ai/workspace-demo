# Curiosity Workspace — Demo Setup Prompt

Copy everything inside the code block below and paste it as your first message to Claude Code
(or any AI coding assistant with MCP access to your workspace).
Fill in the `## Your Details` section before sending.

---

```
You are setting up a Curiosity Workspace demo from a starter template.
Everything you need to know about the project structure is in CLAUDE.md.
Read it first, then follow the steps below in order.

## Your Details
<!-- Fill in before sending -->

Dataset: [describe what the file(s) in storage/ contain — e.g. "a CSV of 250k pharmaceutical products with columns for name, category, side effects, and substitutes"]

Domain context: [one or two sentences on what this workspace is for — e.g. "a medicine explorer for pharmacists to look up drugs, interactions, and alternatives"]

Primary entity: [the most important thing users will search for — e.g. "Medicine"]

Key relationships to model: [e.g. "medicines have side effects, therapeutic indications, and substitute medicines"]

Endpoints I want: [e.g. "search by therapeutic class, look up side effects for a medicine, find medicines with a given side effect"]

Extra instructions: [anything else — UI preferences, fields to highlight, ChatAI tools, etc.]

---

## What to do

### 1. Analyse the data
- Read the file(s) in `storage/` (use `head` or read the first few lines).
- Identify entities (nodes), their key fields, and the relationships between them.
- Note any columns that are multi-valued (comma-separated lists, or repeating columns like `col0…colN`) — these become separate node types connected by edges.

### 2. Write generator.json
Design the graph schema as a `generator.json` file in the project root.
Rules:
- Each entity becomes a node with `keyField`, `color`, `icon`, `sidebar`, and `properties`.
- Relationships become edges with `fromNode`, `toNode`, `name`, `hasMany`.
- Set `overwrite: true` on all nodes initially; you will flip them to `false` after running the generator.
- Set `workspaceName` to something descriptive.
- **Never guess UIcons values.** The full list of 4906 valid names is in `docs/UIcons.txt` (one per line).
  Before choosing an icon, search it:
  ```bash
  grep -i "pill\|medical\|hospital" docs/UIcons.txt
  ```
  Pick an exact name from the results. If nothing fits, use `Document` — it always exists.
- The `frontEnd.primaryNode` should be the main entity the user searches for.

### 3. Run the generator
```bash
dotnet run --project generator/Generator.csproj
```
This scaffolds all node schemas, seed files, front-end views, renderers, and App.cs.

### 4. Write the data loader
- Add a file `data-connector/src/MedicineDataLoader.cs` (or a name appropriate to your domain) that:
  - Reads the CSV/JSON file from `storage/` (search up from current directory if needed).
  - Parses and deduplicates multi-valued columns into separate node lists.
  - Produces the record types expected by the generated `Program.cs` (`Get{Node}s()` returns).
  - Skips self-referential edges (graph DB does not allow edges to self).
- Replace each `data-connector/src/seed/{Node}Seed.cs` so its `Get{Node}s()` delegates to the data loader. Keep the record type definitions in each seed file.
- Flip all nodes in `generator.json` to `overwrite: false` so re-running the generator does not clobber your seed files.

### 5. Compile and test the data connector
```bash
dotnet build data-connector/McpDemo.DataConnector.csproj
```
Fix any compilation errors before proceeding.

### 6. Run the data connector
```bash
source .env && CURIOSITY_URL=$CURIOSITY_URL CURIOSITY_API_TOKEN=$CURIOSITY_API_TOKEN \
  dotnet run --project data-connector/McpDemo.DataConnector.csproj
```
The connector will print counts for each node type when finished.

### 7. Build and upload the front-end
```bash
dotnet build custom-front-end/McpDemo.FrontEnd.csproj -c Release
```
Fix any compilation errors (common issues: invalid UIcons values, stale node files from the old template — delete any `DemoItem*` files left over in `custom-front-end/src/`).

Then upload:
```bash
source .env && curiosity-cli upload-front-end \
  -s "$CURIOSITY_URL" -t "$INTERFACE_UPLOAD_TOKEN" \
  -p custom-front-end/bin/Release/netstandard2.0/h5/
```

### 8. Upload workspace definitions
```bash
source .env && curiosity-cli import-workspace-definitions \
  -s "$CURIOSITY_URL" -t "$CURIOSITY_API_TOKEN" \
  --import-path workspace-definitions --zip true
```

### 9. Configure the workspace via MCP
Use the `curiosity-cli` MCP tools in this order:

**a) Search fields** — for each node type, register its most important fields:
```
mcp__curiosity-cli__add_search_node_type(nodeType, field)
```
Register the primary name/title field first, then any important classification fields.

**b) Entity linking** — makes the NLP pipeline recognise node names as entities in search:
```
mcp__curiosity-cli__configure_linking({ "links": [
  { "nodeType": "...", "field": "Name", "ignoreCase": true, "minimumScore": 0.8 },
  ...
]})
```
Add one entry per node type using its primary name/label field.

**c) Code indexes** — one per node type, emitting the name first (highest search weight) then any classification context:
```
mcp__curiosity-cli__create_code_index(name, nodeType, code)
```
Pattern for the code:
```csharp
var results = new System.Collections.Generic.List<string>();
foreach (var uid in ToIndex)
{
    var nodes = Q().StartAt(uid).ToList();
    foreach (var node in nodes)
    {
        var name = node.GetString("Name"); // or the label field
        if (!string.IsNullOrEmpty(name)) results.Add(name);
        // optionally add secondary fields as a second string
    }
}
return results;
```

**d) Search options**:
```
mcp__curiosity-cli__configure_search_options(useDiacritics: false, useLemma: true, useStopwords: true)
```

**e) REST endpoints** — create at least:
- A stats endpoint (`GET`) returning counts of each node type.
- A "by primary classification" endpoint (`POST` body = class name).
- A "related nodes" endpoint (`POST` body = node key) for each important edge.
- A "reverse lookup" endpoint (`POST` body = related node name) — use `IsRelatedToVia(uid, edgeType)` to find nodes that link to a given target.

Important endpoint patterns:
```csharp
// Count all nodes of a type
Q().StartAt("NodeType").Count()

// Start at a specific node by key
Q().StartAt("NodeType", key).ToList().FirstOrDefault()

// Filter by field value (case-insensitive)
Q().StartAt("NodeType")
   .Where("FieldName", v => v is string s && s.Equals(value, StringComparison.OrdinalIgnoreCase))
   .Take(200).ToList()

// Traverse an outgoing edge
Q().StartAt("NodeType", key).Out("TargetType", "EdgeName").Take(100).ToList()

// Reverse lookup — find all nodes of type A linked to a specific node B
Q().StartAt("NodeTypeA").IsRelatedToVia(targetNode.UID, "EdgeName").Take(200).ToList()
```

### 10. Verify everything works
Call each endpoint you created with `mcp__curiosity-cli__call_endpoint` and confirm sensible results.
Run `mcp__curiosity-cli__list_code_indexes` to check index status.

---

When all steps are complete, summarise:
- Node types created and counts in the graph.
- Edges created.
- Endpoints available (path + what they do).
- Any known limitations or next steps.
```
