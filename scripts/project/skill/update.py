#!/usr/bin/env python3
"""Change how a linked skill takes part in the project's code review; keep what is not given.

Calls the Knowledge Base MCP tool project_skill_update. --review-level turns
review on at that level, --no-review turns it off, --review-notes replaces the
reviewer instructions from a UTF-8 file. Whatever is not given keeps its
current value, read from the Knowledge Base first.

Examples:
    python scripts/project/skill/update.py <projectId> <skillId> --review-level Heavy
    python scripts/project/skill/update.py <projectId> <skillId> --no-review
    python scripts/project/skill/update.py <projectId> <skillId> --review-notes notes.md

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
    review = parser.add_mutually_exclusive_group()
    review.add_argument("--review-level", choices=["Easy", "Medium", "Heavy"], help="run this skill in code review at this level")
    review.add_argument("--no-review", action="store_true", help="stop running this skill in code review")
    parser.add_argument("--review-notes", type=Path, help="UTF-8 file with the new reviewer instructions")
    return parser.parse_args(argv)


def current_link(project_id: str, skill_id: str) -> dict:
    for skill in kb_mcp.rest_get(f"/api/policies/projects/{project_id}").get("skills") or []:
        if str(skill.get("skillId")) == skill_id:
            return skill
    raise kb_mcp.KbMcpError(f"Skill {skill_id} is not linked to project {project_id}.")


def update(args: argparse.Namespace) -> object:
    if args.review_level is None and not args.no_review and args.review_notes is None:
        raise kb_mcp.KbMcpError("Nothing to change: pass --review-level, --no-review or --review-notes.")
    current = current_link(args.project_id, args.skill_id)
    used, level = bool(current.get("usedForReview")), current.get("reviewLevel")
    if args.review_level is not None:
        used, level = True, args.review_level
    if args.no_review:
        used, level = False, None
    notes = kb_mcp.read_text(args.review_notes) if args.review_notes else current.get("reviewNotes")
    return kb_mcp.call_tool("project_skill_update", {
        "projectId": args.project_id, "skillId": args.skill_id,
        "usedForReview": used, "reviewLevel": level, "reviewNotes": notes,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
