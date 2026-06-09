# Search Configuration

Configure search in the workspace admin UI after data has been ingested.

## Full-Text Search (FTS)

Enable FTS on the following node types and fields:

| Node Type | Fields |
|---|---|
| Medicine | Name, ChemicalClass, TherapeuticClass, ActionClass |
| SideEffect | Name |
| Indication | Name |

### Steps

1. Open `http://localhost:8080` and log in as admin.
2. Go to **Management** → **Search** → **Full-Text Search**.
3. For each node type listed above, enable search and select the fields.
4. Save and wait for the index to rebuild (may take a few minutes for large datasets).

The `medicines/search` endpoint (`workspace-definitions/code/endpoints/search-medicines.cs`)
relies on FTS being enabled on `Medicine.Name`.

## AI Search (Vector Search) — Optional

Enable AI Search for semantic similarity queries (e.g. `Q().StartAtSimilarText(...)`).

1. Go to **Management** → **Search** → **AI Search**.
2. Enable on the same node types and fields as FTS (at minimum `Medicine.Name`).
3. Ensure an AI provider is configured (see workspace AI settings / `OPENAI_API_KEY`).

The `medicines/similar` endpoint (the [Similarity Engine](https://docs.curiosity.ai/workspace-build/similarity-and-vector-search/similarity-engine))
uses this embedding index on `Medicine.Name` as its vector signal. Without AI
Search enabled, that signal is simply empty and the endpoint still ranks results
from its graph signals (shared side effects / indications / substitutes).

## Facets and Filters

The front-end's `SearchArea().WithFacets()` automatically picks up:
- **Property facets**: filter by direct node attributes (e.g., TherapeuticClass, ChemicalClass).
- **Related facets**: filter based on graph relationships (e.g., medicines that have a given SideEffect or Indication).

These are configured in **Management** → **Search** → **Facets**.

## When you change the schema

If you add or remove node types or fields, update the search configuration to
match. See the `curiosity-graph-queries` skill (`.claude/skills/`) for how search
queries (`StartSearch`, `StartAtSimilarText`) are written against these indexes.
