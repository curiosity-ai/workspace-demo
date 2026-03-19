# NLP Configuration (Optional)

NLP pipelines extract structure from text fields. For the starter demo, NLP is optional — the dataset already has structured data.

## When to enable NLP

Enable NLP if you want:
- **Entity spotting**: automatically identify entity names in free text.
- **Entity linking**: auto-create edges when spotted entities match existing nodes.

## Setup

1. Open `http://localhost:8080` and log in as admin.
2. Go to **Management** → **Languages** and enable **English**.
3. Go to **Management** → **NLP Pipelines** → create a new **Data Parsing** pipeline.
4. Assign the pipeline to text fields you want to parse:
   - DemoItem → Title, Description
   - DemoItemDetails → Description, FullText
5. Optionally create **Spotter Models**:
   - **Node-based spotters**: automatically spot entity names from graph data.
   - **Pattern spotters**: use regex patterns for structured data.

## When you change the schema

If you rename or add text fields, update the NLP pipeline assignments to match.
