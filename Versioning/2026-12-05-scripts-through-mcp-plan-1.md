# 2026-12-05 · Scripts through MCP · Plan 1

## What changed

| Before | After |
| --- | --- |
| `scripts/update_feature_summary.py` called REST without a key | `scripts/feature/summary/update.py` calls the MCP tool `feature_summary_update` |
| Each script had its own HTTP code | Shared client `scripts/kb_mcp.py` |
| — | `scripts/README.md` with the naming convention and how to write a script |

The other scripts still call REST; later plans of the feature move them.

## Why

- REST calls without a key are refused once authentication is on.
- MCP uses `KB_API_KEY` and the same permissions and tool names the agents already use.
- Every call now carries the Claude Code session, so the change is linked to the chat that made it.

## What you need to do

1. Set `KB_API_KEY` for the agent (Administration → Users → Generate key).
2. Replace `python scripts/update_feature_summary.py <featureId> <file.md>` with `python scripts/feature/summary/update.py <featureId> <file.md>` in your own policies, skills or notes. `--base-url` and `--timeout` no longer exist.
3. Run the script from Claude Code. Codex and manual runs stop with "CLAUDE_CODE_SESSION_ID is not set" until Codex support is added.

## Not checked

- Windows and PowerShell.
- The refused-key test, while the local API ran with `Authentication__Enabled=false`.
