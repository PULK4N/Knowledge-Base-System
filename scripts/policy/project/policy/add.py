#!/usr/bin/env python3
"""Add a project policy from a Markdown file.

Calls the Knowledge Base MCP tool policy_project_policy_add. The policy file's first `# ` line is the title; the rest is the description.

Example:
    python scripts/policy/project/policy/add.py <projectId> policy.md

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
    parser.add_argument("markdown_file", type=Path, help="UTF-8 policy file")
    return parser.parse_args(argv)


def add_policy(args: argparse.Namespace) -> object:
    title, description = kb_mcp.read_policy_file(args.markdown_file)
    return kb_mcp.call_tool("policy_project_policy_add", {"projectId": args.project_id, "title": title, "description": description})


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add_policy(arguments))
