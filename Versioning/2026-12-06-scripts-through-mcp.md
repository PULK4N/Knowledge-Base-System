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

## Policy

The general policy "Use the Knowledge-Base-System scripts for KB writes" (`01a1b719-fd88-70c7-bb69-8585053513be`) now reads as below. The seed migration was edited in place, so a database seeded earlier keeps the old text. Update it with:

```bash
python scripts/policy/general/update.py 01a1b719-fd88-70c7-bb69-8585053513be policy.md
```

where `policy.md` holds the text below, with `# Use the Knowledge-Base-System scripts for KB writes` as its first line.

When a Knowledge Base write carries content from a file, or repeats in a chat (for example appending entries to a skill's content or a new section to a feature plan), do not fetch the content and resend the whole thing through the MCP tools each time; that wastes thousands of tokens per write. Use a script from the Knowledge-Base-System repository's `scripts/` folder. The script reads the file and calls the Knowledge Base MCP itself.

- Find the script by the MCP tool name: the path follows the tool name, for example `feature_plan_update` → `scripts/feature/plan/update.py`. Tools that edit content also have `append.py` and `prepend.py` next to `update.py`.
- Run `python <script> --help` to learn what it does and its arguments. Do not read the script's code unless it fails with an unclear error or does the wrong thing.
- Run scripts from inside Claude Code or Codex. If a script says `KB_API_KEY` or the session ID is missing, stop and tell the user.
- If no script fits, write one following `scripts/README.md`, then run it for every later write of that kind.
