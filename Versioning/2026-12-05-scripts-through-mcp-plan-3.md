# 2026-12-05 · Scripts through MCP · Plan 3

## What changed

Every skill MCP tool that writes has a script under `scripts/skill/`, plus `append` and `prepend` for the two tools that edit content. All of them call MCP through `scripts/kb_mcp.py`; `--help` explains each one.

| Before | After |
| --- | --- |
| `python scripts/create_skill.py SKILL.md [--name] [--description] [--tag]` | `python scripts/skill/add.py SKILL.md [--name] [--description] [--tag] [--reference stored/path=local/file.md]` |
| `python scripts/add_skill_reference.py <skillId> guide.md [--relative-path] [--load-automatically]` | `python scripts/skill/reference/add.py <skillId> guide.md [--relative-path] [--load-automatically]` |
| `python scripts/migrate_codex_skill.py <skill>` | removed |
| — | `skill/update.py`, `append.py`, `prepend.py`, `delete.py`, `use_scenarios/set.py` |
| — | `skill/reference/update.py`, `append.py`, `prepend.py`, `auto_load_update.py`, `delete.py` |
| — | `skill/attachment/add.py`, `delete.py` |

`kb_mcp.py` gained `rest_get` (REST read with `KB_API_KEY`) and the helpers `read_text`, `split_frontmatter` and `join_texts`. `--base-url` and `--timeout` no longer exist.

## Why

- Scripts write through MCP with the agent's key and session, like the agents' own tool calls.
- `update`, `append` and `prepend` read the current state over REST first, because `skill_get` returns one joined text instead of separate fields.

## What you need to do

1. Replace calls to `create_skill.py` and `add_skill_reference.py` in your own policies, skills or notes with the new commands above.
2. Expect these scripts to fail with "No module named migrate_codex_skill" until their own plans replace them: `add_general_policy.py`, `update_feature_plan.py`, `update_feature_record.py`, `add_feature_content.py`, `add_plan_specification.py`, `publish_feature_document.py`.

## Not checked

- Windows and PowerShell.
