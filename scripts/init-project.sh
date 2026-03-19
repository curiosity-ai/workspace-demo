#!/usr/bin/env bash
# init-project.sh — rename the Curiosity Workspace template to your project name.
# Run once after cloning the template.
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

# ── Detect current name from the .sln file ───────────────────────────────────
SLN_FILE="$(ls "$ROOT_DIR"/*.sln 2>/dev/null | head -1)"
if [[ -z "$SLN_FILE" ]]; then
  echo "ERROR: No .sln file found in $ROOT_DIR"
  exit 1
fi

CURRENT_NAME="$(basename "$SLN_FILE" .sln)"

# ── Prompt ────────────────────────────────────────────────────────────────────
echo ""
echo "Curiosity Workspace — Project Initializer"
echo "========================================="
echo "Current project name : $CURRENT_NAME"
echo ""
read -rp "Enter new project name (PascalCase, e.g. AcmeMedDB): " NEW_NAME

NEW_NAME="${NEW_NAME// /}"   # strip accidental spaces

if [[ -z "$NEW_NAME" ]]; then
  echo "ERROR: Name cannot be empty."
  exit 1
fi

if [[ "$NEW_NAME" == "$CURRENT_NAME" ]]; then
  echo "New name matches the current name — nothing to do."
  exit 0
fi

if [[ ! "$NEW_NAME" =~ ^[A-Za-z][A-Za-z0-9.]*$ ]]; then
  echo "ERROR: Name must start with a letter and contain only letters, digits, and dots."
  exit 1
fi

echo ""
echo "Renaming '$CURRENT_NAME' → '$NEW_NAME' ..."

# ── sed helper (macOS vs Linux) ───────────────────────────────────────────────
# Escape dots in the name so they are treated as literals in the regex.
CURRENT_ESCAPED="${CURRENT_NAME//./\\.}"

do_sed() {
  if [[ "$(uname)" == "Darwin" ]]; then
    sed -i '' "s/${CURRENT_ESCAPED}/${NEW_NAME}/g" "$1"
  else
    sed -i "s/${CURRENT_ESCAPED}/${NEW_NAME}/g" "$1"
  fi
}

# ── 1. Replace content in all text files (before renaming) ───────────────────
while IFS= read -r -d '' file; do
  if grep -qF "$CURRENT_NAME" "$file" 2>/dev/null; then
    do_sed "$file"
    echo "  updated  ${file#$ROOT_DIR/}"
  fi
done < <(find "$ROOT_DIR" \
    \( -name "*.sln" -o -name "*.csproj" -o -name "*.cs" \
    -o -name "*.sh"  -o -name "*.md"     -o -name "*.json" \) \
    -not -path "*/.git/*" \
    -not -path "*/bin/*" \
    -not -path "*/obj/*" \
    -print0)

# ── 2. Rename files whose names contain the old project name ─────────────────
while IFS= read -r -d '' file; do
  dir="$(dirname "$file")"
  base="$(basename "$file")"
  new_base="${base//$CURRENT_NAME/$NEW_NAME}"
  if [[ "$base" != "$new_base" ]]; then
    mv "$file" "$dir/$new_base"
    echo "  renamed  $base → $new_base"
  fi
done < <(find "$ROOT_DIR" \
    \( -name "*${CURRENT_NAME}*.sln" -o -name "*${CURRENT_NAME}*.csproj" \) \
    -not -path "*/.git/*" \
    -print0)

echo ""
echo "Done. Project is now '$NEW_NAME'."