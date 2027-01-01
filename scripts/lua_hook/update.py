#!/usr/bin/env python3
"""Update a Lua hook. Fields that are not given stay as they are.

Calls the Knowledge Base MCP tool lua_hook_update. Needs an administrator's key.

Example:
    python scripts/lua_hook/update.py <hookId> --file slack.lua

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
    parser = argparse.ArgumentParser(description=__doc__ + "\n" + kb_lua_hook.SCRIPT_FORMAT, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("hook_id", type=kb_mcp.uuid_argument, help="ID of the hook")
    parser.add_argument("--name", help="new name")
    parser.add_argument("--event-name", help="new event version or family; see event/list.py")
    parser.add_argument("--file", type=Path, help="UTF-8 Lua file with the new script")
    return parser.parse_args(argv)


def update(args: argparse.Namespace) -> object:
    script = kb_mcp.read_text(args.file) if args.file else None
    hook = kb_mcp.call_tool("lua_hook_get", {"hookId": args.hook_id})
    return kb_mcp.call_tool("lua_hook_update", {
        "hookId": args.hook_id,
        "name": hook["name"] if args.name is None else args.name,
        "eventName": hook["eventName"] if args.event_name is None else args.event_name,
        "script": hook["script"] if script is None else script,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
