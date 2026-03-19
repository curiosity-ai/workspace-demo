#!/usr/bin/env bash
# Builds and uploads the custom front-end without touching the data connector.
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

require_command dotnet "Install .NET SDK 10+ from: https://dotnet.microsoft.com/download"

if [[ -z "${INTERFACE_UPLOAD_TOKEN:-}" || "${INTERFACE_UPLOAD_TOKEN}" == "replace-with-interface-upload-token" ]]; then
  echo "Missing INTERFACE_UPLOAD_TOKEN. Set it in $ROOT_DIR/.env"
  echo "Generate one in the workspace admin UI: Settings > Tokens > New > Interface Upload"
  exit 1
fi

# Detect project name from .sln
SLN_FILE="$(ls "$ROOT_DIR"/*.sln 2>/dev/null | head -1)"
PROJECT_NAME="$(basename "$SLN_FILE" .sln)"

echo "Building front-end..."
dotnet build "$ROOT_DIR/custom-front-end/$PROJECT_NAME.FrontEnd.csproj" -c Release

FRONTEND_OUTPUT="$ROOT_DIR/custom-front-end/bin/Release/netstandard2.0/h5"

require_command curiosity-cli "Install Curiosity CLI: dotnet tool install --global Curiosity.CLI"
echo "Uploading front-end to $CURIOSITY_URL ..."

curiosity-cli upload-front-end -s "$CURIOSITY_URL" -t "$INTERFACE_UPLOAD_TOKEN" -p "$FRONTEND_OUTPUT"
echo "Done. Front-end uploaded."

if [[ -n "${CURIOSITY_API_TOKEN:-}" && "${CURIOSITY_API_TOKEN}" != "replace-with-api-token" ]]; then
  echo "Uploading workspace definitions (endpoints + chat-ai-tools)..."
  curiosity-cli import-workspace-definitions -s "$CURIOSITY_URL" -t "$CURIOSITY_API_TOKEN" --import-path "$ROOT_DIR/workspace-definitions" --zip true
else
  echo "Skipping workspace definitions upload (CURIOSITY_API_TOKEN not set)."
fi
