#!/usr/bin/env python3
"""Turn a project's sandbox auto-create on or off.

Calls the Knowledge Base MCP tool project_sandbox_auto_create_set. With it on,
the sandbox runner keeps a container running for each of the project's
sandboxes. Needs a key with sandbox.write.

Examples:
    python scripts/project/sandbox_auto_create/set.py <projectId> on
    python scripts/project/sandbox_auto_create/set.py <projectId> off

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
    parser.add_argument("state", choices=["on", "off"], help="on or off")
    return parser.parse_args(argv)


def set_auto_create(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("project_sandbox_auto_create_set", {
        "projectId": args.project_id, "enabled": args.state == "on",
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: set_auto_create(arguments))
