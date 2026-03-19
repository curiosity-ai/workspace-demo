#!/usr/bin/env bash
echo "Starting Curiosity Workspace Starter..."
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
    if [[ -n "${2:-}" ]]; then
      echo "$2"
    fi
    exit 1
  fi
}

require_command dotnet "Install .NET SDK 10+ from: https://dotnet.microsoft.com/download"
require_command h5 "Install h5 compiler: dotnet tool install --global h5-compiler"
require_command curl "Install curl and ensure it is available in PATH."

if [[ -z "${CURIOSITY_API_TOKEN:-}" || "${CURIOSITY_API_TOKEN}" == "replace-with-api-token" ]]; then
  echo "Missing CURIOSITY_API_TOKEN. Set it in $ROOT_DIR/.env"
  echo "See $ROOT_DIR/docs/API-KEYS.md"
  exit 1
fi

if ! curl -fsS "$CURIOSITY_URL" >/dev/null 2>&1; then
  echo "Workspace is not reachable at $CURIOSITY_URL"
  echo "Run $ROOT_DIR/scripts/init-workspace.sh first."
  exit 1
fi

# Detect project name from .sln
SLN_FILE="$(ls "$ROOT_DIR"/*.sln 2>/dev/null | head -1)"
PROJECT_NAME="$(basename "$SLN_FILE" .sln)"

echo "Running data connector..."
dotnet run --project "$ROOT_DIR/data-connector/$PROJECT_NAME.DataConnector.csproj"

echo "Building front-end..."
dotnet build "$ROOT_DIR/custom-front-end/$PROJECT_NAME.FrontEnd.csproj" -c Release

FRONTEND_OUTPUT="$ROOT_DIR/custom-front-end/bin/Release/netstandard2.0/h5"
if [[ ! -d "$FRONTEND_OUTPUT" ]]; then
  FRONTEND_OUTPUT="$ROOT_DIR/custom-front-end/bin/\${Configuration}/netstandard2.0/h5"
fi

if [[ -n "${INTERFACE_UPLOAD_TOKEN:-}" && "${INTERFACE_UPLOAD_TOKEN}" != "replace-with-interface-upload-token" ]]; then
  require_command curiosity-cli "Install Curiosity CLI: dotnet tool install --global Curiosity.CLI"
  echo "Uploading front-end..."
  curiosity-cli upload-front-end -s "$CURIOSITY_URL" -t "$INTERFACE_UPLOAD_TOKEN" -p "$FRONTEND_OUTPUT"
else
  echo "Skipping front-end upload (INTERFACE_UPLOAD_TOKEN not set)."
  echo "You can upload manually from: $FRONTEND_OUTPUT"
fi

if [[ -n "${CURIOSITY_API_TOKEN:-}" && "${CURIOSITY_API_TOKEN}" != "replace-with-api-token" ]]; then
  require_command curiosity-cli "Install Curiosity CLI: dotnet tool install --global Curiosity.CLI"
  echo "Uploading workspace definitions (endpoints + chat-ai-tools)..."
  curiosity-cli import-workspace-definitions -s "$CURIOSITY_URL" -t "$CURIOSITY_API_TOKEN" --import-path "$ROOT_DIR/workspace-definitions" --zip true
else
  echo "Skipping workspace definitions upload (CURIOSITY_API_TOKEN not set)."
fi

echo "Done. Workspace starter is ready."
