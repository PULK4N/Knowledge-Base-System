#!/usr/bin/env python3
"""Add the text of a UTF-8 file to the start of a plan's content.

Reads it from the Knowledge Base, puts the file's text at the start with
exactly one blank line between them, and saves it with the MCP tool
feature_plan_update. Title, status, type, info and record links stay as they are.

Example:
    python scripts/feature/plan/prepend.py <featureId> <planId> intro.md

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
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file whose text is added")
    return parser.parse_args(argv)


def current_feature(feature_id: str) -> dict:
    return kb_mcp.rest_get(f"/api/features/{feature_id}")


def find(items: list, item_id: str, what: str) -> dict:
    for item in items or []:
        if str(item.get("id")) == item_id:
            return item
    raise kb_mcp.KbMcpError(f"The feature has no {what} {item_id}.")


def current_plan(feature_id: str, plan_id: str) -> dict:
    return find(current_feature(feature_id).get("plans"), plan_id, "plan")


def prepend(args: argparse.Namespace) -> object:
    addition = kb_mcp.read_text(args.markdown_file)
    plan = current_plan(args.feature_id, args.plan_id)
    return kb_mcp.call_tool("feature_plan_update", {
        "featureId": args.feature_id, "planId": args.plan_id, "title": plan["title"],
        "content": kb_mcp.join_texts(addition, plan["content"]),
        "contentType": plan.get("contentType") or "Markdown", "additionalInfo": plan.get("additionalInfo") or "",
        "status": plan["status"],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: prepend(arguments))
