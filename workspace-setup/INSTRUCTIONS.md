# Workspace Setup

## Option 1: Docker Compose (recommended — all platforms)

```bash
docker compose up -d workspace
```

This starts the workspace at `http://localhost:8080` with persistent storage in `./data/init/`.

The instance name and port are controlled by two variables in `.env`:

| Variable | Default | Purpose |
|---|---|---|
| `WORKSPACE_INSTANCE` | `init` | Unique name for this workspace — used in container names and the local data folder (`./data/<name>/`) |
| `WORKSPACE_PORT` | `8080` | Host port the workspace is available on |

**Running multiple workspaces side-by-side:** create a separate `.env` file per instance with a different `WORKSPACE_INSTANCE` and `WORKSPACE_PORT`, then pass it explicitly:

```bash
docker compose --env-file .env.project2 up -d workspace
```

Each instance gets its own container names and isolated storage, so they can all run simultaneously.

## Option 2: Standalone Docker

**macOS / Linux:**
```bash
mkdir -p ~/curiosity/storage
docker run -d \
  --name curiosity-workspace \
  -p 8080:8080 \
  -v ~/curiosity/storage:/data/ \
  -e storage=/data/curiosity \
  curiosityai/curiosity
```

**Windows (PowerShell):**
```powershell
New-Item -ItemType Directory -Path "$HOME\curiosity\storage" -Force
docker run -d `
  --name curiosity-workspace `
  -p 8080:8080 `
  -v "$HOME\curiosity\storage:/data/" `
  -e "storage=/data/curiosity" `
  curiosityai/curiosity
```

## Option 3: Init script

**macOS / Linux:**
```bash
./scripts/init-workspace.sh
```

**Windows (PowerShell):**
```powershell
.\scripts\init-workspace.ps1
```

This script checks if the workspace is already running and only creates/starts Docker when needed.

## Option 4: Windows Installer (Windows only)

Download and run the installer from the Curiosity website. This installs the workspace as a native Windows service — no Docker required.

## Initial Configuration

1. Open `http://localhost:8080` in your browser.
2. Log in with default credentials: `admin` / `admin`.
3. Follow the setup wizard to name your workspace.
4. Generate tokens:
   - **API Token**: Go to admin UI → Connectors → New connector → copy the token.
   - **Interface Upload Token**: Go to admin UI → Settings → Interfaces → Generate upload token.
5. Put tokens in `.env`:

   **macOS / Linux:**
   ```bash
   cp .env.example .env
   ```
   **Windows (PowerShell):**
   ```powershell
   Copy-Item .env.example .env
   ```

See [`../docs/API-KEYS.md`](../docs/API-KEYS.md) for detailed token instructions.

## Apple Silicon (M1/M2/M3)

The workspace image is linux/amd64. Docker Desktop handles emulation automatically. If you see issues, set in `.env`:

```
CURIOSITY_WORKSPACE_PLATFORM=linux/amd64
```

## Windows Docker Notes

- Install **Docker Desktop for Windows** with the **WSL 2** backend enabled.
- If PowerShell scripts are blocked, run: `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned`

## Verifying the workspace

```bash
curl -s http://localhost:8080/ | head -1
# Should return HTML content
```

**Windows (PowerShell):**
```powershell
(Invoke-WebRequest -Uri http://localhost:8080/ -UseBasicParsing).StatusCode
# Should return 200
```

Or check Docker:
```bash
docker ps | grep curiosity
```
