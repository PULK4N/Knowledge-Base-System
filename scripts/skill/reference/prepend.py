#!/usr/bin/env python3
"""Add the text of a UTF-8 file to the start of a skill reference.

Reads the reference's current content from the Knowledge Base, puts the file's
text at the start with exactly one blank line between them, and saves it with
the MCP tool skill_reference_update. The auto-load setting is kept.

Example:
    python scripts/skill/reference/prepend.py <skillId> references/setup.md intro.md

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
    parser.add_argument("skill_id", type=kb_mcp.uuid_argument, help="ID of the skill")
    parser.add_argument("relative_path", help="path of the reference as stored in the skill, e.g. references/setup.md")
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file with the text to use")
    return parser.parse_args(argv)


def current_reference(skill_id: str, relative_path: str) -> dict[str, object]:
    references = kb_mcp.rest_get(f"/api/skills/{skill_id}").get("references") or {}
    if relative_path not in references:
        raise kb_mcp.KbMcpError(f"Skill {skill_id} has no reference {relative_path}.")
    return references[relative_path]


def prepend_reference(args: argparse.Namespace) -> object:
    current = current_reference(args.skill_id, args.relative_path)
    return kb_mcp.call_tool(
        "skill_reference_update",
        {"skillId": args.skill_id, "relativePath": args.relative_path,
         "content": kb_mcp.join_texts(kb_mcp.read_text(args.markdown_file), str(current["content"] or "")), "loadAutomatically": bool(current.get("loadAutomatically"))},
    )


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: prepend_reference(arguments))
