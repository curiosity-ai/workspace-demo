#!/usr/bin/env bash
# Uploads workspace definitions (endpoints + ChatAI tools) without building or touching other components.
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

if [[ -f "$ROOT_DIR/.env" ]]; then
  set -a
  # shellcheck disable=SC1091
  source "$ROOT_DIR/.env"
  set +a
fi

CURIOSITY_URL="${CURIOSITY_URL:-http://localhost:8080/}"

require_command() {
  if ! command -v "$1" >/dev/null 2>&1; then
    echo "Missing required command: $1"
    [[ -n "${2:-}" ]] && echo "$2"
    exit 1
  fi
}

if [[ -z "${CURIOSITY_API_TOKEN:-}" || "${CURIOSITY_API_TOKEN}" == "replace-with-api-token" ]]; then
  echo "Missing CURIOSITY_API_TOKEN. Set it in $ROOT_DIR/.env"
  echo "See $ROOT_DIR/docs/API-KEYS.md"
  exit 1
fi

require_command curiosity-cli "Install Curiosity CLI: dotnet tool install --global Curiosity.CLI"

echo "Uploading workspace definitions (endpoints + chat-ai-tools) to $CURIOSITY_URL ..."
curiosity-cli import-workspace-definitions -s "$CURIOSITY_URL" -t "$CURIOSITY_API_TOKEN" --import-path "$ROOT_DIR/workspace-definitions" --zip true
echo "Done. Workspace definitions uploaded."
