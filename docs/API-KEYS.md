# Tokens and API Keys

The workspace uses one bearer token per surface. **You normally don't have to create any
of them**: the CLI signs in to the workspace and issues them itself.

| Variable | Used by |
|---|---|
| `MSK_LIBRARY_TOKEN` | Data connector, workspace-definitions uploads, `configure`, workspace cleaner |
| `MSK_INTERFACE_TOKEN` | Front-end upload via `curiosity-cli` |
| `MSK_ENDPOINTS_TOKEN` | Calling custom REST endpoints |

Each is optional in `.env`. When one is empty, the CLI issues that surface's token at
deploy time; when one is set, that value is used as-is and no token is issued for it.

## Option A — let the CLI issue the tokens (default)

The CLI does exactly what the admin UI's token screen does, over HTTP:

1. `POST {CURIOSITY_URL}api/login/create` with `{ "Username": …, "Password": … }`
   returns a session JWT.
2. With that JWT as the bearer token, one call per surface issues a long-lived token:
   - `GET api/library/token?purpose=…&duration=…` → `MSK_LIBRARY_TOKEN`
   - `GET api/library/token-front-end-upload?purpose=…&duration=…` → `MSK_INTERFACE_TOKEN`
   - `GET api/endpoints/token/*?purpose=…&duration=…` → `MSK_ENDPOINTS_TOKEN`

So the only thing `.env` needs is the account to sign in with:

```bash
# .env — a fresh workspace starts with admin/admin
CURIOSITY_USERNAME=admin
CURIOSITY_PASSWORD=admin

# Optional: how long the issued tokens stay valid (days, default 365)
# CURIOSITY_TOKEN_DAYS=365
```

Notes:

- Use a **system-admin** account: the `configure` step's admin calls (search / AI-search /
  facets / NLP) need one, and only an admin can issue library tokens.
- Tokens are issued per run and live in the CLI process (and the data-connector subprocess
  it starts). To keep a token around, either paste it into `.env` or create one in the
  admin UI — see option B.
- Sign-in cannot complete non-interactively for accounts behind SSO or two-factor auth.
  Use option B for those.

## Option B — create the tokens in the admin UI

1. Open `http://localhost:8080` and log in as admin.
2. **Library token** — go to **Management** → **Connectors**, click **New Connector**,
   name it, and copy the generated token into `MSK_LIBRARY_TOKEN`.
3. **Interface upload token** — go to **Management** → **Settings** → **Interfaces**,
   click **Generate Upload Token**, and copy it into `MSK_INTERFACE_TOKEN`.

Any token set this way wins over option A for that surface.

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

## Summary

```bash
# .env
CURIOSITY_URL=http://localhost:8080/
CURIOSITY_USERNAME=admin              # account the CLI signs in with
CURIOSITY_PASSWORD=admin
MSK_LIBRARY_TOKEN=                    # leave empty: issued at deploy time
MSK_INTERFACE_TOKEN=                  # leave empty: issued at deploy time
MSK_ENDPOINTS_TOKEN=                  # leave empty: issued at deploy time
OPENAI_API_KEY=sk-your-openai-key     # optional
```

Use long, random secrets and do NOT reuse these in a production deployment.
