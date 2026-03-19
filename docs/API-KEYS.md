# Tokens and API Keys

## CURIOSITY_API_TOKEN (required)

Used by: data connector, workspace definitions uploads, workspace cleaner.

**How to generate:**
1. Open `http://localhost:8080` and log in as admin.
2. Go to **Management** → **Connectors**.
3. Click **New Connector** and give it a name (e.g., "My Connector").
4. Copy the generated token.
5. Set in `.env`:
   ```
   CURIOSITY_API_TOKEN=your-token-here
   ```

## INTERFACE_UPLOAD_TOKEN (recommended)

Used by: front-end upload via `curiosity-cli`.

**How to generate:**
1. Open `http://localhost:8080` and log in as admin.
2. Go to **Management** → **Settings** → **Interfaces**.
3. Click **Generate Upload Token**.
4. Copy the token.
5. Set in `.env`:
   ```
   INTERFACE_UPLOAD_TOKEN=your-token-here
   ```

Without this token, you can still manually upload the front-end by zipping the `h5/` output folder and uploading via the admin UI.

## OPENAI_API_KEY (optional)

Used by: AI search (vector embeddings) and ChatAI (LLM completions).

Only needed if your workspace uses OpenAI as the AI provider.

**How to get:**
1. Go to [platform.openai.com](https://platform.openai.com).
2. Create an API key in your account settings.
3. Set in `.env`:
   ```
   OPENAI_API_KEY=sk-...
   ```

Then configure the AI provider in the workspace admin UI:
**Management** → **Settings** → **AI** → select OpenAI and enter your key.

## Token summary

```bash
# .env
CURIOSITY_URL=http://localhost:8080/
CURIOSITY_API_TOKEN=your-connector-token
INTERFACE_UPLOAD_TOKEN=your-upload-token
OPENAI_API_KEY=sk-your-openai-key
```
