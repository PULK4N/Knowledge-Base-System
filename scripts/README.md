# Knowledge Base scripts

Scripts that write large content (plans, skills, references, overviews) to the Knowledge Base from a file, so the content never passes through an agent's context. They call the Knowledge Base MCP through the shared `scripts/kb_mcp.py`.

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

On success a script prints the tool result as JSON. On failure it prints one line to stderr and exits with code 1.

The overview script accepts `--verbose` to print each MCP HTTP response status
and body to stderr while keeping the JSON tool result on stdout. The API key is
redacted from diagnostics. Connection failures include their underlying error;
when no response arrives, there is no HTTP body to print.
HTTP failure status and response body are always printed to stderr, even without
`--verbose`. This is required for every Knowledge Base script; scripts using
`kb_mcp.py` inherit it from the shared client.

## Naming convention

A script's path follows the MCP tool it calls: split the tool name by `_`, the last word is the file name.

| MCP tool | Script |
| --- | --- |
| `feature_summary_update` | `scripts/feature/summary/update.py` |
| `feature_plan_update` | `scripts/feature/plan/update.py` |
| `skill_reference_add` | `scripts/skill/reference/add.py` |
| `policy_general_add` | `scripts/policy/general/add.py` |

A script that makes several calls takes the path of its main tool.

## Writing a new script

- Keep the script's own command-line arguments; build the tool arguments inside it.
- Call the tool with `kb_mcp.call_tool("<tool>", {...})` and wrap the entry point in `kb_mcp.run(...)`.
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
```

The refused-key test is skipped while the API runs with `Authentication__Enabled=false`.

Run the tests from Claude Code or Codex with `KB_API_KEY` and an existing chat
memory. They cover the inherited environment, each session variable, priority,
blank values, missing settings and a refused key. Authenticated REST reads check
that the saved summary history links to a memory with the expected session ID;
all feature writes and cleanup use MCP. Windows and PowerShell remain untested.
