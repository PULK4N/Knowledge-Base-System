#!/usr/bin/env python3
"""Link a skill to a project, optionally for code review.

Calls the Knowledge Base MCP tool project_skill_add. --review-level makes code
review run this skill at that level; --review-notes reads extra reviewer
instructions from a UTF-8 file.

Examples:
    python scripts/project/skill/add.py <projectId> <skillId>
    python scripts/project/skill/add.py <projectId> <skillId> --review-level Medium --review-notes notes.md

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
    parser.add_argument("skill_id", type=kb_mcp.uuid_argument, help="ID of the linked skill")
    parser.add_argument("--review-level", choices=["Easy", "Medium", "Heavy"], help="run this skill in code review at this level")
    parser.add_argument("--review-notes", type=Path, help="UTF-8 file with extra instructions for the reviewer")
    return parser.parse_args(argv)


def add(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("project_skill_add", {
        "projectId": args.project_id, "skillId": args.skill_id,
        "usedForReview": args.review_level is not None, "reviewLevel": args.review_level,
        "reviewNotes": kb_mcp.read_text(args.review_notes) if args.review_notes else None,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
