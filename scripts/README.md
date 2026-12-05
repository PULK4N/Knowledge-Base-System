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
| `CLAUDE_CODE_SESSION_ID` | Set by Claude Code for every command; sent as `sessionId` so the change is linked to the chat |

On success a script prints the tool result as JSON. On failure it prints one line to stderr and exits with code 1.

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
python -m unittest scripts/tests/test_feature_summary_update_flow.py
```

The refused-key test is skipped while the API runs with `Authentication__Enabled=false`.
