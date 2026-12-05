#!/usr/bin/env python3
"""Change a reviewer's title, description or level on a plan; keep what is not given.

Calls the Knowledge Base MCP tool feature_plan_reviewer_update. With a reviewer file, title and
description come from it; --title overrides the title. Whatever is not given
keeps its current value, read from the Knowledge Base first. The file's first `# ` line is the title; the rest is the Markdown description.

Examples:
    python scripts/feature/plan/reviewer/update.py <featureId> <planId> <reviewerId> reviewer.md
    python scripts/feature/plan/reviewer/update.py <featureId> <planId> <reviewerId> --level Heavy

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
    parser.add_argument("feature_id", type=kb_mcp.uuid_argument, help="ID of the feature")
    parser.add_argument("plan_id", type=kb_mcp.uuid_argument, help="ID of the plan")
    parser.add_argument("reviewer_id", type=kb_mcp.uuid_argument, help="ID of the reviewer")
    parser.add_argument("markdown_file", type=Path, nargs="?", help="optional UTF-8 reviewer file")
    parser.add_argument("--title", help="new title")
    parser.add_argument("--level", choices=["Easy", "Medium", "Heavy"], help="new review level")
    return parser.parse_args(argv)


def current_feature(feature_id: str) -> dict:
    return kb_mcp.rest_get(f"/api/features/{feature_id}")


def find(items: list, item_id: str, what: str) -> dict:
    for item in items or []:
        if str(item.get("id")) == item_id:
            return item
    raise kb_mcp.KbMcpError(f"The feature has no {what} {item_id}.")


def current_plan_of(args: argparse.Namespace) -> dict:
    return find(current_feature(args.feature_id).get("plans"), args.plan_id, "plan")


def current_reviewer(args: argparse.Namespace) -> dict:
    return find(current_plan_of(args).get("reviewers"), args.reviewer_id, "reviewer")


def update(args: argparse.Namespace) -> object:
    if args.markdown_file is None and args.title is None and args.level is None:
        raise kb_mcp.KbMcpError("Nothing to change: pass a reviewer file, --title or --level.")
    current = current_reviewer(args)
    title, description = current["title"], current["description"]
    if args.markdown_file is not None:
        title, description = kb_mcp.read_policy_file(args.markdown_file)
    return kb_mcp.call_tool("feature_plan_reviewer_update", {
        "featureId": args.feature_id, "planId": args.plan_id, "reviewerId": args.reviewer_id, "title": (args.title or title).strip(),
        "description": description, "reviewLevel": args.level or current["reviewLevel"],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
