#!/usr/bin/env python3
"""Run a Lua hook script once with the event and state you give.

HTTP requests are really sent; nothing is saved or tried again.

Calls the Knowledge Base MCP tool lua_hook_test. Needs an administrator's key.

Example:
    python scripts/lua_hook/test.py slack.lua --event event.json --state state.json

Prints the tool result as JSON. On failure prints the error to stderr and exits 1.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_lua_hook  # noqa: E402
import kb_mcp  # noqa: E402


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__ + "\n" + kb_lua_hook.SCRIPT_FORMAT, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("file", type=Path, help="UTF-8 Lua file with the script")
    parser.add_argument("--event", type=Path, help="JSON file the script receives as event")
    parser.add_argument("--state", type=Path, help="JSON file the script receives as state")
    return parser.parse_args(argv)


def read_json(path: Path) -> object:
    try:
        return json.loads(kb_mcp.read_text(path))
    except json.JSONDecodeError as error:
        raise kb_mcp.KbMcpError(f"{path} is not valid JSON: {error}") from None


def test(args: argparse.Namespace) -> object:
    values = {"script": kb_mcp.read_text(args.file)}
    if args.event:
        values["event"] = read_json(args.event)
    if args.state:
        values["state"] = read_json(args.state)
    return kb_mcp.call_tool("lua_hook_test", values)


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: test(arguments))
