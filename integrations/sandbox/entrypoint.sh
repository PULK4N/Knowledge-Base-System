#!/usr/bin/env bash
# Prepares Codex in a sandbox container, then hands over to the supervisor.
set -euo pipefail

: "${KB_URL:?KB_URL must be set}"
if [[ ${KB_MANAGED:-} == 1 ]]; then
  exec python3 /opt/kb-sandbox/managed.py
fi

: "${KB_API_KEY:?KB_API_KEY must be set}"
export MCP_KNOWLEDGE_BASE_URL="${KB_URL%/}/mcp"
export CODEX_HOME="${CODEX_HOME:-$HOME/.codex}"
mkdir -p "$CODEX_HOME"

if [ ! -s "$CODEX_HOME/auth.json" ]; then
  echo "No Codex login: copy ~/.codex/auth.json into $CODEX_HOME before starting the container." >&2
  exit 1
fi

# The plugin's MCP server address points at localhost; inside the container the KB is elsewhere.
marketplace="$HOME/kb-marketplace"
rm -rf "$marketplace"
cp -r /opt/kb-marketplace "$marketplace"
python3 - "$marketplace/plugins/mcp-knowledge-base/.mcp.json" "$MCP_KNOWLEDGE_BASE_URL" <<'PY'
import json, sys
path, url = sys.argv[1], sys.argv[2]
config = json.load(open(path))
config["mcpServers"]["mcp-knowledge-base"]["url"] = url
json.dump(config, open(path, "w"), indent=2)
PY

if ! grep -q '^\[features\]' "$CODEX_HOME/config.toml" 2>/dev/null; then
  printf '[features]\nhooks = true\n' >> "$CODEX_HOME/config.toml"
fi
codex plugin marketplace add "$marketplace" >/dev/null 2>&1 || true
codex plugin add mcp-knowledge-base@knowledge-base-codex

if [[ ${1:-} == prepare ]]; then
  exit 0
fi
exec python3 /opt/kb-sandbox/supervisor.py
