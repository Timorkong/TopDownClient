#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
CLIENT_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
LUBAN_DLL="$SCRIPT_DIR/Tools/Luban/Luban.dll"
CONF_ROOT="$SCRIPT_DIR"

if [ ! -f "$LUBAN_DLL" ]; then
  echo "Luban.dll not found: $LUBAN_DLL"
  echo "Put Luban tool files under Client/Tools/Luban/Tools/Luban/."
  exit 1
fi

python3 "$CONF_ROOT/generate_tables.py"

dotnet "$LUBAN_DLL" \
  -t client \
  -c cs-simple-json \
  -d json \
  --conf "$CONF_ROOT/luban.conf" \
  -x outputCodeDir="$CLIENT_ROOT/Packages/com.topdown.data/Runtime/Generated" \
  -x outputDataDir="$CLIENT_ROOT/Assets/Data/Table" \
  -x pathValidator.rootDir="$CLIENT_ROOT" \
  "$@"
