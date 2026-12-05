#!/usr/bin/env python3
"""Add a reviewer to a plan, with a review level.

Calls the Knowledge Base MCP tool feature_plan_reviewer_add. The file's first `# ` line is the title; the rest is the Markdown description. It is copied to the feature when the plan completes.

Example:
    python scripts/feature/plan/reviewer/add.py <featureId> <planId> reviewer.md --level Medium

Prints the tool result (with the new reviewerId) as JSON.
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
    parser.add_argument("feature_id", type=kb_mcp.uuid_argument, help="ID of the feature")
    parser.add_argument("plan_id", type=kb_mcp.uuid_argument, help="ID of the plan")
    parser.add_argument("markdown_file", type=Path, help="UTF-8 reviewer file")
    parser.add_argument("--level", required=True, choices=["Easy", "Medium", "Heavy"], help="review level")
    return parser.parse_args(argv)


def add(args: argparse.Namespace) -> object:
    title, description = kb_mcp.read_policy_file(args.markdown_file)
    return kb_mcp.call_tool("feature_plan_reviewer_add", {
        "featureId": args.feature_id, "planId": args.plan_id, "title": title, "description": description, "reviewLevel": args.level,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
