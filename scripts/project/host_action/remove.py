#!/usr/bin/env python3
"""Remove a host action from a project.

Calls the Knowledge Base MCP tool project_host_action_remove. Needs a key with
sandbox.write.

Example:
    python scripts/project/host_action/remove.py <projectId> <actionId>

Prints the tool result as JSON.
The shared MCP client prints HTTP response status and body to stderr with the
API key redacted. On failure exits 1.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_mcp  # noqa: E402


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("project_id", type=kb_mcp.uuid_argument, help="ID of the project")
    parser.add_argument("action_id", type=kb_mcp.uuid_argument, help="ID of the host action")
    return parser.parse_args(argv)


def remove(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("project_host_action_remove", {"projectId": args.project_id, "actionId": args.action_id})


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: remove(arguments))
