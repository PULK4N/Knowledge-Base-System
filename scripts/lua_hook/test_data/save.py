#!/usr/bin/env python3
"""Save the event and state to test a Lua hook with, in place of the ones saved before.

Calls the Knowledge Base MCP tool lua_hook_test_data_save. Needs an administrator's key.
lua_hook/get.py and the Hooks page show them.

Example:
    python scripts/lua_hook/test_data/save.py <hookId> event.json state.json

Prints the tool result as JSON. On failure prints the error to stderr and exits 1.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_lua_hook  # noqa: E402
import kb_mcp  # noqa: E402


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("hook_id", type=kb_mcp.uuid_argument, help="ID of the hook")
    parser.add_argument("event", type=Path, help="JSON file the script receives as event")
    parser.add_argument("state", type=Path, help="JSON file the script receives as state")
    return parser.parse_args(argv)


def save(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("lua_hook_test_data_save", {
        "hookId": args.hook_id, "event": kb_lua_hook.read_json(args.event), "state": kb_lua_hook.read_json(args.state),
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: save(arguments))
