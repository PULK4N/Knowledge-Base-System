# 2026-12-05 · Scripts through MCP · Plan 4

## What changed

Every policy MCP tool that writes has a script under `scripts/policy/`, plus `append` and `prepend` for the four tools that edit a policy's text. `--help` explains each one.

| Before | After |
| --- | --- |
| `python scripts/add_general_policy.py a.md b.md [--update <policyId>] [--dry-run]` | `python scripts/policy/general/add.py a.md` (one file per run) and `python scripts/policy/general/update.py <policyId> a.md` |
| — | `policy/general/append.py`, `prepend.py`, `remove.py` |
| — | `policy/topic/create.py`, `update.py`, `remove.py` and `policy/topic/policy/{add,update,append,prepend,remove}.py` |
| — | `policy/agent_family/create.py`, `update.py`, `remove.py` and `policy/agent_family/policy/{add,update,append,prepend,remove}.py` |
| — | `policy/project/policy/{add,update,append,prepend,remove}.py` |

The policy file format is unchanged: the first `# ` line is the title, the rest is the description. `generate_general_policy_seed_migration.py` now reads policy files itself.

## Why

- Policy writes go through MCP with the agent's key and session.
- `update`, `append` and `prepend` read the current policy over REST first, so fields that are not given are kept.

## What you need to do

1. Replace `add_general_policy.py` in your own policies, skills or notes with the commands above. `--dry-run` no longer exists; read the file instead.
2. Add several policies with a shell loop: `for f in policies/*.md; do python scripts/policy/general/add.py "$f"; done`.

## Not checked

- Windows and PowerShell.
