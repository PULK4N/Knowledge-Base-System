#!/usr/bin/env python3
"""Add a review note to a plan: a reviewed decision that intended behaviour is not a defect.

Calls the Knowledge Base MCP tool feature_plan_review_note_add. The file's first `# ` line is the title; the rest is the Markdown content.
Later reviews do not report the same finding again. It is copied to the feature when the plan completes.

Example:
    python scripts/feature/plan/review_note/add.py <featureId> <planId> note.md

Prints the tool result (with the new reviewNoteId) as JSON.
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
    parser.add_argument("markdown_file", type=Path, help="UTF-8 review note file")
    return parser.parse_args(argv)


def add(args: argparse.Namespace) -> object:
    title, content = kb_mcp.read_policy_file(args.markdown_file)
    return kb_mcp.call_tool("feature_plan_review_note_add", {"featureId": args.feature_id, "planId": args.plan_id, "title": title, "content": content})


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
