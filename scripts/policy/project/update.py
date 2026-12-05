#!/usr/bin/env python3
"""Change a project's name or description; keep what is not given.

Calls the Knowledge Base MCP tool policy_project_update. Whatever is not given
keeps its current value, read from the Knowledge Base first.

Examples:
    python scripts/policy/project/update.py <projectId> --name NewName
    python scripts/policy/project/update.py <projectId> --description "New description"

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
    parser.add_argument("--name", help="new project name")
    parser.add_argument("--description", help="new project description")
    return parser.parse_args(argv)


def current_project(project_id: str) -> dict:
    return kb_mcp.rest_get(f"/api/policies/projects/{project_id}")


def update(args: argparse.Namespace) -> object:
    if args.name is None and args.description is None:
        raise kb_mcp.KbMcpError("Nothing to change: pass --name or --description.")
    current = current_project(args.project_id)
    return kb_mcp.call_tool("policy_project_update", {
        "projectId": args.project_id,
        "projectName": args.name if args.name is not None else current["projectName"],
        "projectDescription": args.description if args.description is not None else current["projectDescription"],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
