# 2026-12-05 · Scripts through MCP · Plan 2

## What changed

| Location | Change |
| --- | --- |
| `scripts/kb_mcp.py` | Session lookup now uses the first nonblank value from `CLAUDE_CODE_SESSION_ID`, `CODEX_THREAD_ID`, then `CODEX_SESSION_ID` |
| `scripts/feature/summary/update.py` | `--help` documents Claude Code and Codex support |
| `scripts/tests/test_feature_summary_update_flow.py` | Live checks cover each session source, priority, blank values, missing settings and saved attribution |
| `scripts/README.md` | Documents prerequisites, lookup order and verification |

Codex previously failed because the shared helper required the Claude Code session variable. It now uses the inherited Codex session and sends it as `sessionId` through the same MCP transport. Values are trimmed. If no session variable is set, the script prints a clear error and exits 1 before contacting the server.

## What you need to do

1. Make `KB_API_KEY` available to Claude Code or Codex.
2. Run scripts from an agent session that already has a memory in the Knowledge Base. The existing Codex memory hook creates that link; the backend rejects a session with no memory.
3. Keep using the same command-line arguments. The script reads the inherited session variables automatically. Use `--help` for a script's instructions.

## Verification

Run from the repository root in an agent session with `KB_API_KEY`, its session variable and an existing Knowledge Base memory:

```bash
python scripts/feature/summary/update.py --help
python -m unittest -fv scripts/tests/test_feature_summary_update_flow.py
```

The live run passed three test methods, including eight session lookup cases. One refused-key test was skipped because the local MCP accepted the deliberately invalid key; authentication rejection was not verified in this run. Tests create and remove temporary features through MCP. Authenticated REST reads confirm that saved summary updates link to the expected memory thread.

## Not checked

- Windows and PowerShell.
- Rejection of invalid keys while authentication is enabled.
