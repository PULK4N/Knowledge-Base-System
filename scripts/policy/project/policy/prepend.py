#!/usr/bin/env python3
"""Add the text of a UTF-8 file to the start of a project policy's description.

Reads the policy from the Knowledge Base, puts the file's text at the start
with exactly one blank line between them, and saves it with the MCP tool
policy_project_policy_update. The title stays as it is.

Example:
    python scripts/policy/project/policy/prepend.py <projectId> <policyId> intro.md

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
    parser.add_argument("policy_id", type=kb_mcp.uuid_argument, help="ID of the policy")
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file whose text is added")
    return parser.parse_args(argv)


def current_policy(args: argparse.Namespace) -> dict:
    return kb_mcp.rest_get(f"/api/policies/projects/{args.project_id}/policies/{args.policy_id}")


def prepend_policy(args: argparse.Namespace) -> object:
    addition = kb_mcp.read_text(args.markdown_file)
    current = current_policy(args)
    return kb_mcp.call_tool(
        "policy_project_policy_update",
        {"projectId": args.project_id, "policyId": args.policy_id, "title": current["title"], "description": kb_mcp.join_texts(addition, current["description"])},
    )


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: prepend_policy(arguments))
