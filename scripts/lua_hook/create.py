#!/usr/bin/env python3
"""Create a Lua hook that runs after a backend event is saved.

Calls the Knowledge Base MCP tool lua_hook_create. Needs an administrator's key.

Example:
    python scripts/lua_hook/create.py "Tell Slack" AgentTaskCompleted slack.lua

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
    parser.add_argument("name", help="name of the hook")
    parser.add_argument("event_name", help="an exact version such as AgentTaskCompletedV1, or a family such as AgentTaskCompleted; see event/list.py")
    parser.add_argument("file", type=Path, help="UTF-8 Lua file with the script")
    parser.add_argument("--disabled", action="store_true", help="save the hook turned off")
    return parser.parse_args(argv)


def create(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("lua_hook_create", {
        "name": args.name, "eventName": args.event_name, "script": kb_mcp.read_text(args.file),
        "isEnabled": not args.disabled,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: create(arguments))
