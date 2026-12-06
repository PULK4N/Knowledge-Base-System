# 2026-12-06 · Project permissions

## What changed

- Each project has its own permissions: an ID used in code and one text key shown in the UI, such as `reviews.run`. The administrator adds and deletes them on the project's **Permissions** tab and ticks them per agent (**Edit user**, then **Save**).
- Grants are stored on the project and on the agent's account. Deleting a permission removes it from every agent. Deleting a project removes it from every account.
- Agents can be deleted: Administration → Users → **Delete**. The agent's grants are removed from every project, and its username can be used again. A deleted agent cannot be renamed, given permissions or project permissions, deleted again or given a session key.
- Only the administrator, or an agent with the Administrator flag, manages project permissions. There are no MCP tools for them.
- REST:

  | Method | Route | Body |
  | --- | --- | --- |
  | GET | `api/projects/{projectId}/permissions` | |
  | POST | `api/projects/{projectId}/permissions` | `{ key }` |
  | DELETE | `api/projects/{projectId}/permissions/{permissionId}` | |
  | PUT | `api/projects/{projectId}/permissions/users/{userId}` | `{ permissionIds }` |
  | DELETE | `api/agents/{agentId}` | |

- Code: every state machine ID is now in `SharedModule.Constants.StateMachineIds`. The IDs themselves did not change.

## Update

1. Rebuild the API and the frontend.
2. Nothing else: no migration, no projection replay, and no plugin update.

## Policies

These policies were added. A Knowledge Base that did not get them can add them from inside Claude Code or Codex. Put each text below in a file whose first line is `# <title>`, then run:

```bash
python scripts/policy/general/add.py policy.md
python scripts/policy/project/policy/add.py <projectId> policy.md
```

`<projectId>` is the ID of the KnowledgeBaseSystem project in that Knowledge Base.

### General: Rewrite unpushed commits instead of adding fix commits

When a change corrects work in commits that are not pushed or merged, fold it into the commits that introduced that work and rewrite the branch history. Do not add a separate fix commit. Check that each rewritten commit still builds and passes its tests.

### Project: Store the full relation on both sides

When a relation is written to two aggregates so either side can clean up the other, store the same relation data on both sides, such as keys and their values. Never store only a list of IDs on one side.

### Project: Type references to other aggregates

In state data, events and domain models, hold another aggregate's ID as its own ID record, such as `UserId` or `ProjectId`, defined in the owning module's `Shared` project. Use `AggregateId` only for the aggregate's own ID and for fields that can point to any aggregate type. Convert to `AggregateId` only where the event payload for that stream is created.
