# 2026-12-05 · Scripts through MCP · Plan 6

## What changed

Every feature MCP tool that writes has a script under `scripts/feature/`, plus `append` and `prepend` for the overview, plans, records, review notes and reviewers. `--help` explains each one.

| Before | After |
| --- | --- |
| `add_feature_content.py feature --project-id P --name N --summary S --status T` | `feature/add.py P N overview.md --status T` |
| `add_feature_content.py plan F plan.md --title T --branch B [--previous-plan-id P]` | `feature/plan/add.py F plan.md --title T --branch B [--previous-plan-id P]` |
| `add_feature_content.py record F notes.md --type T --title X --plan-id P` | `feature/record/add.py F notes.md --title X --type T --plan-id P` |
| `publish_feature_document.py plan\|record F file.md --title T ...` | `feature/plan/add.py` or `feature/record/add.py` |
| `update_feature_plan.py F P plan.md --title T --status S` | `feature/plan/update.py F P plan.md` (title and status kept unless given) |
| `update_feature_record.py F R notes.md --title T` | `feature/record/update.py F R notes.md` (title, type and source kept unless given) |
| `add_plan_specification.py F spec.json [--plan-id P]` | one run per item: `feature/requirement/add.py`, `feature/dod/add.py`, `feature/dod/state/set.py`, `feature/script/add.py` with `--plan-id P` |
| — | status, branch, composite branch, plan status, previous plan, plan branches and sources, review notes and reviewers (feature and plan), and update, remove and move for the specification |

## Why

- Feature writes go through MCP with the agent's key and session.
- `update`, `append` and `prepend` read the current feature over REST first, so fields that are not given are kept. The old `update_feature_plan.py` reset the status unless you passed it.

## What you need to do

1. Replace the old commands in your own policies, skills or notes with the ones above. `--base-url` and `--timeout` no longer exist.
2. A specification JSON file is no longer read. Add each requirement, definition of done and script with its own run, and pass the printed IDs to the next run (`--requirement-id`, `--dod-id`).

## Not checked

- Windows and PowerShell.
