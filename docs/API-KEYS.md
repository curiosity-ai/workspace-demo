# Tokens and API Keys

The workspace uses one bearer token per surface. All three live in `.env` under their
`MSK_*` names, whether you **mint** them with the CLI (no UI login) or **create** them
in the admin UI:

| Variable | Required | Used by |
|---|---|---|
| `MSK_LIBRARY_TOKEN` | **Yes** | Data connector, workspace-definitions uploads, `configure`, workspace cleaner |
| `MSK_INTERFACE_TOKEN` | Recommended | Front-end upload via `curiosity-cli` |
| `MSK_ENDPOINTS_TOKEN` | Optional | Calling custom REST endpoints |

There are two ways to obtain them. Minting (option A) is the fastest for a fresh local
deploy; the admin UI (option B) is there if you prefer clicking through it.

## Option A — mint the tokens (no UI login)

Generate one signing key, then mint one long-lived token per surface with it.
`init-workspace` and Docker Compose pass `MSK_JWT_KEY` + the tokens to the workspace
container, which then accepts them as valid signed tokens.

The tokens are **not** arbitrary strings — the server validates each one's JWT
signature and surface claim, deriving its verification key from `MSK_JWT_KEY`. That
key must match the one used to mint them, or the server rejects them.

```bash
# 1. Generate a signing key once (a 64-byte base64 value). Keep it secret and
#    stable — changing it invalidates every token minted with it.
KEY=$(curiosity-cli generate-jwt-key)

# 2. Mint one long-lived token per surface, signed with that key.
#    library   -> data connector + endpoint & tool uploads (MSK_LIBRARY_TOKEN)
#    interface -> front-end upload (MSK_INTERFACE_TOKEN)
#    endpoints -> calling custom REST endpoints (MSK_ENDPOINTS_TOKEN)
LIBRARY=$(curiosity-cli mint-token   -s library   -k "$KEY")
INTERFACE=$(curiosity-cli mint-token -s interface -k "$KEY")
ENDPOINTS=$(curiosity-cli mint-token -s endpoints -k "$KEY")

# 3. Pin them in .env. MSK_JWT_KEY must match the key used above, or the server
#    rejects the tokens as invalid signatures.
cat >> .env <<EOF
MSK_JWT_KEY=$KEY
MSK_LIBRARY_TOKEN=$LIBRARY
MSK_INTERFACE_TOKEN=$INTERFACE
MSK_ENDPOINTS_TOKEN=$ENDPOINTS
EOF
```

Notes:

- If `MSK_JWT_KEY` is left unset, the server falls back to deriving its key from the
  graph name (`MosaikGraph` by default) — so for a quick local test you can mint with
  `-k MosaikGraph` and skip step 1, but set a real key for anything shared. If the
  workspace is **already running** without `MSK_JWT_KEY`, either restart it so it picks
  up the key, or mint against its current key with `-k MosaikGraph`.
- `generate-jwt-key` / `mint-token` require a `curiosity-cli` new enough to include
  them; if the installed tool predates the feature, run from source:
  `dotnet run --project <path-to>/Curiosity.CLI.csproj -- mint-token -s library -k "$KEY"`.
- The `configure` step's admin calls need a token minted by a **system-admin** user;
  the library token satisfies this for automated deploys.

## Option B — create the tokens in the admin UI

1. Open `http://localhost:8080` and log in as admin.
2. **Library token** — go to **Management** → **Connectors**, click **New Connector**,
   name it, and copy the generated token into `MSK_LIBRARY_TOKEN`.
3. **Interface upload token** — go to **Management** → **Settings** → **Interfaces**,
   click **Generate Upload Token**, and copy it into `MSK_INTERFACE_TOKEN`.
4. Leave `MSK_JWT_KEY` empty when using UI-created tokens.

Without an interface token you can still upload the front-end manually by zipping the
`h5/` output folder and uploading it via the admin UI.

## OPENAI_API_KEY (optional)

Used by: AI search (vector embeddings) and ChatAI (LLM completions). Only needed if
your workspace uses OpenAI as the AI provider.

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
MSK_JWT_KEY=your-signing-key          # only when minting; leave empty for UI tokens
MSK_LIBRARY_TOKEN=your-library-token
MSK_INTERFACE_TOKEN=your-interface-token
MSK_ENDPOINTS_TOKEN=your-endpoints-token
OPENAI_API_KEY=sk-your-openai-key     # optional
```

Use long, random secrets and do NOT reuse these in a production deployment.
