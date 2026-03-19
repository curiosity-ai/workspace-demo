# Search Configuration

Configure search in the workspace admin UI after data has been ingested.

## Full-Text Search (FTS)

Enable FTS on the following node types and fields:

| Node Type | Fields |
|---|---|
| DemoItem | Title, Description, Category |
| DemoItemDetails | Title, Description |

### Steps

1. Open `http://localhost:8080` and log in as admin.
2. Go to **Management** → **Search** → **Full-Text Search**.
3. For each node type listed above, enable search and select the fields.
4. Save and wait for the index to rebuild (may take a few minutes for large datasets).

## AI Search (Vector Search) — Optional

Enable AI Search for semantic similarity queries.

1. Go to **Management** → **Search** → **AI Search**.
2. Enable on the same node types and fields as FTS.
3. Ensure an AI provider is configured (see workspace AI settings).

## Facets and Filters

The front-end's `SearchArea().WithFacets()` automatically picks up:
- **Property facets**: filter by direct node attributes (e.g., Category).
- **Related facets**: filter based on graph relationships.

These are configured in **Management** → **Search** → **Facets**.

## When you change the schema

If you add or remove node types or fields, update the search configuration to match.
