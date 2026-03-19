#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

if [[ -f "$ROOT_DIR/.env" ]]; then
  set -a
  # shellcheck disable=SC1091
  source "$ROOT_DIR/.env"
  set +a
fi

CURIOSITY_URL="${CURIOSITY_URL:-http://localhost:8080/}"
CURIOSITY_CONTAINER_NAME="${CURIOSITY_CONTAINER_NAME:-curiosity-init}"
CURIOSITY_STORAGE_DIR="${CURIOSITY_STORAGE_DIR:-$ROOT_DIR/storage}"
CURIOSITY_IMAGE="${CURIOSITY_IMAGE:-curiosityai/curiosity}"
CURIOSITY_STARTUP_TIMEOUT_SECONDS="${CURIOSITY_STARTUP_TIMEOUT_SECONDS:-600}"

require_command() {
  if ! command -v "$1" >/dev/null 2>&1; then
    echo "Missing required command: $1"
    if [[ -n "${2:-}" ]]; then
      echo "$2"
    fi
    exit 1
  fi
}

workspace_ready() {
  curl -fsS "$CURIOSITY_URL" >/dev/null 2>&1
}

start_or_create_container() {
  mkdir -p "$CURIOSITY_STORAGE_DIR"

  if docker ps -a --format '{{.Names}}' | grep -Fxq "$CURIOSITY_CONTAINER_NAME"; then
    if [[ "$(docker inspect -f '{{.State.Running}}' "$CURIOSITY_CONTAINER_NAME")" != "true" ]]; then
      echo "Starting existing container ($CURIOSITY_CONTAINER_NAME)..."
      docker start "$CURIOSITY_CONTAINER_NAME" >/dev/null
    else
      echo "Container ($CURIOSITY_CONTAINER_NAME) is already running."
    fi
  else
    echo "Creating and starting container ($CURIOSITY_CONTAINER_NAME)..."
    docker run -d \
      --name "$CURIOSITY_CONTAINER_NAME" \
      -p 8080:8080 \
      -v "$CURIOSITY_STORAGE_DIR:/data/" \
      -e storage=/data/curiosity \
      "$CURIOSITY_IMAGE" >/dev/null
  fi
}

container_exists() {
  docker ps -a --format '{{.Names}}' | grep -Fxq "$CURIOSITY_CONTAINER_NAME"
}

container_running() {
  [[ "$(docker inspect -f '{{.State.Running}}' "$CURIOSITY_CONTAINER_NAME")" == "true" ]]
}

require_command docker "Install Docker Desktop and ensure docker is running."
require_command curl "Install curl and ensure it is available in PATH."

echo "Checking workspace availability at $CURIOSITY_URL"
if workspace_ready; then
  echo "Workspace is already responding."
else
  echo "Workspace is not responding. Starting local Docker workspace..."
  start_or_create_container

  max_attempts=$((CURIOSITY_STARTUP_TIMEOUT_SECONDS / 2))
  if [[ "$max_attempts" -lt 1 ]]; then
    max_attempts=1
  fi

  echo "Waiting for workspace to become ready (timeout: ${CURIOSITY_STARTUP_TIMEOUT_SECONDS}s)..."
  ready=0
  for ((i = 1; i <= max_attempts; i++)); do
    if workspace_ready; then
      ready=1
      break
    fi
    if container_exists && ! container_running; then
      echo "Container $CURIOSITY_CONTAINER_NAME stopped before workspace became ready."
      echo "Recent container logs:"
      docker logs --tail 60 "$CURIOSITY_CONTAINER_NAME" || true
      exit 1
    fi
    sleep 2
  done

  if [[ "$ready" -ne 1 ]]; then
    echo "Workspace did not become reachable in time at $CURIOSITY_URL."
    exit 1
  fi
fi

cat <<EOF

Workspace is running at: $CURIOSITY_URL

Next steps:
1. Open the workspace in your browser and sign in (default: admin/admin for fresh local setup).
2. Finish the initial workspace setup wizard.
3. Generate API tokens in the admin UI:
   - API token -> set CURIOSITY_API_TOKEN in .env
   - Interface upload token (optional) -> set INTERFACE_UPLOAD_TOKEN in .env
4. If .env does not exist, create it:
   cp .env.example .env
5. Run the second script:
   ./scripts/run-demo.sh

Token guide: $ROOT_DIR/docs/API-KEYS.md
EOF
