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
- Project state is read from a projection that catches up about a second after a write. Running a read-modify-write script (`update`, `append`, `prepend`) right after another write to the same project can overwrite that write. Wait until the change shows up first.

## Not checked

- Windows and PowerShell.
