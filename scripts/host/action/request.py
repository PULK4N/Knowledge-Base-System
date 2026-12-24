#!/usr/bin/env python3
"""Ask the sandbox runner to run one of the project's host actions.

Calls the Knowledge Base MCP tool host_action_request. The repository path is
KB_REPOSITORY_PATH when set (inside a sandbox container), otherwise the current
folder; it must be one of a project's repository paths. The reply comes at once;
for an action with Interrupt on, the result arrives later as a message in the
agent's thread, otherwise output.log in the action's output folder ends with a
"finished:" line. The agent needs the action's project permission.

Examples:
    python scripts/host/action/request.py build
    python scripts/host/action/request.py commit --args '{"message": "Add tests"}'
    python scripts/host/action/request.py commit --args-file args.json

Prints the tool result as JSON.
The shared MCP client prints HTTP response status and body to stderr with the
API key redacted. On failure exits 1.
"""

from __future__ import annotations

import argparse
import json
import os
import sys
from pathlib import Path

sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_mcp  # noqa: E402


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("action", help="the host action's name")
    source = parser.add_mutually_exclusive_group()
    source.add_argument("--args", help="the action's arguments as a JSON object")
    source.add_argument("--args-file", type=Path, help="UTF-8 file with the arguments as a JSON object")
    return parser.parse_args(argv)


def action_args(args: argparse.Namespace) -> dict:
    text = kb_mcp.read_text(args.args_file) if args.args_file else (args.args or "{}")
    try:
        value = json.loads(text)
    except json.JSONDecodeError as error:
        raise kb_mcp.KbMcpError(f"The arguments are not valid JSON: {error}") from None
    if not isinstance(value, dict):
        raise kb_mcp.KbMcpError("The arguments must be a JSON object.")
    return value


def repository_path() -> str:
    return os.environ.get("KB_REPOSITORY_PATH", "").strip() or os.getcwd()


def request(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("host_action_request", {
        "action": args.action, "args": action_args(args), "repositoryPath": repository_path(),
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: request(arguments))
