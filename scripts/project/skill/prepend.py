#!/usr/bin/env python3
"""Add the text of a UTF-8 file to the start of a linked skill's review notes.

Reads the link from the Knowledge Base, puts the file's text at the start of
the reviewer instructions with exactly one blank line between them, and saves
it with the MCP tool project_skill_update. Review on/off and level are kept.

Example:
    python scripts/project/skill/prepend.py <projectId> <skillId> intro.md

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
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file whose text is added")
    return parser.parse_args(argv)


def current_link(project_id: str, skill_id: str) -> dict:
    for skill in kb_mcp.rest_get(f"/api/policies/projects/{project_id}").get("skills") or []:
        if str(skill.get("skillId")) == skill_id:
            return skill
    raise kb_mcp.KbMcpError(f"Skill {skill_id} is not linked to project {project_id}.")


def prepend(args: argparse.Namespace) -> object:
    addition = kb_mcp.read_text(args.markdown_file)
    current = current_link(args.project_id, args.skill_id)
    return kb_mcp.call_tool("project_skill_update", {
        "projectId": args.project_id, "skillId": args.skill_id,
        "usedForReview": bool(current.get("usedForReview")), "reviewLevel": current.get("reviewLevel"),
        "reviewNotes": kb_mcp.join_texts(addition, str(current.get("reviewNotes") or "")),
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: prepend(arguments))
