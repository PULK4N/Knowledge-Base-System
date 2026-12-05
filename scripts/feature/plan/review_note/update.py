#!/usr/bin/env python3
"""Change a review note's title or content on a plan; keep what is not given.

Calls the Knowledge Base MCP tool feature_plan_review_note_update. With a note file, title and content come
from it; --title overrides the title. Whatever is not given keeps its current
value, read from the Knowledge Base first. The file's first `# ` line is the title; the rest is the Markdown content.

Examples:
    python scripts/feature/plan/review_note/update.py <featureId> <planId> <reviewNoteId> note.md
    python scripts/feature/plan/review_note/update.py <featureId> <planId> <reviewNoteId> --title "New title"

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
    parser.add_argument("review_note_id", type=kb_mcp.uuid_argument, help="ID of the review note")
    parser.add_argument("markdown_file", type=Path, nargs="?", help="optional UTF-8 review note file")
    parser.add_argument("--title", help="new title")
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


def current_note(args: argparse.Namespace) -> dict:
    return find(current_plan_of(args).get("reviewNotes"), args.review_note_id, "review note")


def update(args: argparse.Namespace) -> object:
    if args.markdown_file is None and args.title is None:
        raise kb_mcp.KbMcpError("Nothing to change: pass a note file or --title.")
    current = current_note(args)
    title, content = current["title"], current["content"]
    if args.markdown_file is not None:
        title, content = kb_mcp.read_policy_file(args.markdown_file)
    return kb_mcp.call_tool("feature_plan_review_note_update", {
        "featureId": args.feature_id, "planId": args.plan_id, "reviewNoteId": args.review_note_id, "title": (args.title or title).strip(), "content": content,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
