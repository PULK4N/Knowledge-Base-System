# 2026-12-06 · Scripts through MCP

## What changed

- Scripts that write to the Knowledge Base call the MCP (`localhost:5231/mcp`) through `scripts/kb_mcp.py` instead of REST.
- Every MCP write tool has a script. Its path follows the tool name: `feature_plan_update` → `scripts/feature/plan/update.py`. Tools that edit content also have `append.py` and `prepend.py`.
- `python <script> --help` explains each script. Conventions are in `scripts/README.md`.

## Old scripts

| Deleted | Use instead |
| --- | --- |
| `create_skill.py` | `skill/add.py` |
| `add_skill_reference.py` | `skill/reference/add.py` |
| `migrate_codex_skill.py` | — |
| `add_general_policy.py` | `policy/general/add.py`, `update.py` |
| `update_feature_summary.py` | `feature/summary/update.py` |
| `update_feature_plan.py` | `feature/plan/update.py` |
| `update_feature_record.py` | `feature/record/update.py` |
| `add_feature_content.py`, `publish_feature_document.py` | `feature/add.py`, `feature/plan/add.py`, `feature/record/add.py` |
| `add_plan_specification.py` | `feature/requirement/add.py`, `feature/dod/add.py`, `feature/dod/state/set.py`, `feature/script/add.py`, one run per item |

`--base-url`, `--timeout` and `--dry-run` no longer exist.

## Setup

1. Generate a key: Administration → Users → Generate key.
2. Claude Code: add it to `~/.claude/settings.json`:

   ```json
   {
     "env": {
       "KB_API_KEY": "<key>"
     }
   }
   ```

3. Codex: add it to `~/.codex/config.toml`:

   ```toml
   [shell_environment_policy.set]
   KB_API_KEY = "<key>"
   ```

4. Restart the agent.
5. Run scripts from inside Claude Code or Codex. The agent sets the session ID (`CLAUDE_CODE_SESSION_ID` or `CODEX_THREAD_ID`), and the script links the change to that chat. The chat must already have a memory in the Knowledge Base.

## Not checked

- Windows and PowerShell.
