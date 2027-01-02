# Knowledge Base scripts

Use the scripts for Knowledge Base reads and writes. Scripts that write large content read it from a file so it stays out of the agent context. They call the Knowledge Base MCP through the shared `scripts/kb_mcp.py`.

## Running a script

Run from the repository root. Every script explains itself:

```bash
python scripts/feature/summary/update.py --help
```

Scripts need:

| Setting | Why |
| --- | --- |
| `KB_API_KEY` | Sent as `Authorization: Bearer` to `http://localhost:5231/mcp` |
| Agent session ID | First nonblank value from `CLAUDE_CODE_SESSION_ID`, `CODEX_THREAD_ID`, then `CODEX_SESSION_ID`; sent as `sessionId` so the change is linked to the chat |

Run from Claude Code or Codex so the script inherits its session variable. Values
are trimmed, and missing or blank values fall through to the next variable. The
session must already have a memory in the Knowledge Base. If all three variables
are missing or blank, the script exits with a message naming them.

On success a script prints the tool result as JSON. On failure it prints the error
to stderr and exits with code 1.

Set `KB_MCP_DEBUG=1` to print successful HTTP response status and body to
stderr, including failures, with the API key redacted. Connection failures include
their underlying error; when no response arrives, there is no HTTP body to print.
Every Knowledge Base script inherits this behavior by calling `kb_mcp.call_tool`;
individual scripts need no diagnostic argument or logging setup. By default successful calls print only their result. Use `KB_URL` for a separate API host and `MCP_KNOWLEDGE_BASE_URL` for an explicit MCP endpoint.

## Naming convention

A script's path follows the MCP tool it calls: split the tool name by `_`, the last word is the file name.

| MCP tool | Script |
| --- | --- |
| `feature_summary_update` | `scripts/feature/summary/update.py` |
| `feature_plan_update` | `scripts/feature/plan/update.py` |
| `skill_reference_add` | `scripts/skill/reference/add.py` |
| `policy_general_add` | `scripts/policy/general/add.py` |

After the area, the action words stay joined with `_`:

| MCP tool | Script |
| --- | --- |
| `skill_use_scenarios_set` | `scripts/skill/use_scenarios/set.py` |
| `skill_reference_auto_load_update` | `scripts/skill/reference/auto_load_update.py` |

Every registered operation has a script, including runtime tools such as `host_action_request`
(`scripts/host/action/request.py`) and `memory_summary_add` (`scripts/memory/summary/add.py`). The read tool
`memory_prompt_window_get` has `scripts/memory/prompt_window/get.py`.
Agents outside a sandbox wait for a host action's result with `scripts/host/action/wait.py
<requestId>`: it blocks for at most the Default Wait Time in Settings, then prints the result
(exit 0) or "still running" (exit 2).
The sandbox scripts (`scripts/project/host_action/`, `scripts/project/sandbox/`,
`scripts/project/sandbox_auto_create/`) need a key with `sandbox.write`; their `update.py` keeps
every field not given, and Lua scripts, schemas and templates are read from files.

The schedule scripts (`scripts/schedule/`) need an administrator's key and are refused inside a sandbox, because a
schedule can run scripts on the host. `create.py` and `update.py` read the schedule from a JSON file; `create.py --help`
shows its format. Changes take the revision that `get.py` prints.

The Lua hook scripts (`scripts/lua_hook/`) need an administrator's key. `create.py`, `update.py` and `test.py` read the
Lua from a file; their `--help` shows what the script receives. `update.py` keeps every field not given. `test.py` runs
a script once with an event and a state from JSON files, and really sends its HTTP requests.
`test_data/save.py` keeps an event and a state with a hook for later tests.

A script that makes several calls takes the path of its main tool. Every tool that
edits content also gets `append.py` and `prepend.py` next to its `update.py`
(`scripts/skill/append.py`, `scripts/skill/reference/prepend.py`). Read scripts use positional arguments for required values and named options for optional filters. For instance, run `python scripts/skill/search.py "how to write a plan" plan` from this repository. Use `--help` for the script’s arguments.

## File formats

| Kind | Format |
| --- | --- |
| Skill | Optional YAML frontmatter (`name`, `description`, `tags`); the rest is the content |
| Policy, project proposal note, review note, reviewer | First line `# Title`; the rest is the description or content |
| Feature overview, plan, record, script snapshot | Sent unchanged; a title comes from `--title` |

Plan branches are given as `[PLANID:]BRANCH`: a branch of another plan, or the feature
branch when no plan ID is given.

## A new skill shows up late in a project

`/api/policies/projects/{id}` replays the project's events, so it shows every write
at once. Only its `skills` list joins the skill summary table, which catches up about a
second after `skill_add`. Until then a newly created skill is missing from the
project, and `project/skill/update.py`, `append.py` and `prepend.py` stop with
"Skill ... is not linked". Run them again a moment later.

## Writing a new script

- Keep the script's own command-line arguments; build the tool arguments inside it.
- Call the tool with `kb_mcp.call_tool("<tool>", {...})` and wrap the entry point in `kb_mcp.run(...)`.
- When a write needs the current state (keep fields, append, prepend), read it with
  `kb_mcp.rest_get("/api/...")`, which sends the same `KB_API_KEY`. Writes always go through MCP.
- Use the shared helpers in `kb_mcp.py` (`read_text`, `split_frontmatter`, `read_policy_file`,
  `join_texts`, `path_segment` for names such as topics in REST paths);
  never import from another script.
- Give it a full `--help`: what it does, every argument, and an example run (module docstring + `RawDescriptionHelpFormatter`).
- From a subfolder, import the client with:

```python
sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_mcp
```

## Tests

Full-flow tests run against the local MCP, create their own data and remove it at the end:

```bash
python -m unittest -f scripts/tests/test_feature_summary_update_flow.py
python -m unittest -f scripts/tests/test_skill_scripts_flow.py
python -m unittest -f scripts/tests/test_policy_scripts_flow.py
python -m unittest -f scripts/tests/test_project_scripts_flow.py
python -m unittest -f scripts/tests/test_feature_scripts_flow.py
python -m unittest -f scripts/tests/test_sandbox_scripts_flow.py
```

The sandbox flow test needs an administrator key, because it makes a project permission and an
agent over REST. `host/action/request.py`, `host/action/wait.py` and `memory/summary/add.py` and
`memory/prompt_window/get.py` are tested without the Knowledge Base:

```bash
python -m unittest scripts/tests/test_runtime_scripts.py
```

`python -m unittest scripts/tests/test_schedule_scripts.py` checks the schedule file without the Knowledge Base.
`python -m unittest scripts/tests/test_lua_hook_scripts.py` does the same for the Lua hook scripts.

The refused-key test is skipped while the API runs with `Authentication__Enabled=false`.

Run the tests from Claude Code or Codex with `KB_API_KEY` and an existing chat
memory. They cover the inherited environment, each session variable, priority,
blank values, missing settings and a refused key. Authenticated REST reads check
that the saved summary history links to a memory with the expected session ID;
all feature writes and cleanup use MCP. Windows and PowerShell remain untested.

## Sandbox runner

`scripts/sandbox.py runner` runs the host actions that sandbox agents request. Run one per host
machine; it serves every project repository that exists on that machine.

1. Create an administrator agent in Administration → Users and generate its key.
2. Start it: `python scripts/sandbox.py runner`. Stop it with Ctrl+C; running actions are stopped
   and reported failed.
3. On the first start it creates `~/.kb-sandbox/config.json`, readable only by you, and waits.
   Put the key in `runnerApiKey`; the runner starts within a few seconds of the key working:

   ```json
   { "kbUrl": "http://localhost:5231", "runnerApiKey": "<key>" }
   ```

   A key the KB rejects, or one that is not an administrator's, makes it wait the same way.

Each run writes `<repo>/.sandbox/<actionName>_<requestId>/output.log`, plus any files the script
puts in `$SANDBOX_OUTPUT_DIR`. The log ends with `finished: <status>, exit code <code>`; an agent gets
the result as a message only for an action with **Interrupt** on. `.sandbox/` is added to the repository's `.git/info/exclude`. The
runner's own log is `~/.kb-sandbox/logs/runner.log`, kept for 7 days. `KB_SANDBOX_HOME` moves
`~/.kb-sandbox`.

### Sandbox containers

The runner also runs the scripts of sequences and schedules from the Tasks page. They wait in the same
folder queues as host actions, so one folder runs one of them at a time. A script writes to
`.sandbox/script_<taskId>/output.log`, and the runner sends its last 50 lines to the task. Without a
running runner a script waits, and so does its sequence. A script that was running when the runner
stopped counts as interrupted and ends its sequence as failed.

The runner also keeps one container per sandbox of every project with **Auto-create sandboxes**
on, for repositories on this machine. Every 30 seconds it creates missing containers, recreates
those whose agent, repository or image changed, and removes those whose sandbox is gone.

Starting the runner recreates all of these containers, so they get the host's current Codex login.
This stops any agent turn that is running; the agents' homes are kept. After `codex login`, restart
the runner.

Build the image first, from the repository root:

```bash
docker build -f integrations/sandbox/Dockerfile -t kb-sandbox-codex .
```

Each container:

- mounts the repository at `/workspace`, `.git` included, so agents can commit; commits carry the host's
  git name and email. Hooks and settings an agent writes in `.git` also run on the host;
- runs as the host user, so files it writes belong to you;
- gets a new session key of its agent, and a copy of `~/.codex/auth.json` in
  `~/.kb-sandbox/codex/<container>/` (log in to Codex on the host first);
- joins the Docker network `knowledge-base-sandboxes`, which `docker compose up -d` creates. The API
  sends the messages written in the web app to port 8700 there; the port is not published on the host,
  and the container refuses every caller but the `knowledge-base-api` container;
- writes `supervisor.log` to `~/.kb-sandbox/logs/<container>/`.

`python scripts/sandbox.py create --agent-id <id> --repository <path>` starts a one-off container
the runner never removes. Optional config keys: `containerKbUrl` (default: `kbUrl` with `localhost`
replaced by `host.docker.internal`) and `image` (default `kb-sandbox-codex`).
