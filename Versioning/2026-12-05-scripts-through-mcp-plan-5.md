# 2026-12-05 · Scripts through MCP · Plan 5

## What changed

Every project MCP tool that writes has a script, plus `append` and `prepend` for proposal notes and for a linked skill's review notes. `--help` explains each one.

| Area | Scripts |
| --- | --- |
| Project | `project/create.py`, `policy/project/update.py`, `policy/project/delete.py` |
| Repositories and topics | `policy/project/repository/add.py`, `policy/project/topic/add.py`, `policy/project/topic/remove.py` |
| Proposal notes | `project/proposal_note/{add,update,append,prepend,remove}.py` |
| Linked skills | `project/skill/{add,update,append,prepend,remove}.py` |
| Review level models | `project/review_level_models/set.py` |

No earlier script is replaced.

## Why

- Project writes go through MCP with the agent's key and session, like the other areas of this feature.

## What you need to do

- Nothing for existing scripts.
- A skill created a moment ago can be missing from the project's skills for about a second, because skill names come from the skill summary table. `project/skill/update.py`, `append.py` and `prepend.py` then stop with "Skill ... is not linked"; run them again.

## Not checked

- Windows and PowerShell.
